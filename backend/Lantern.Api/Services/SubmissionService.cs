using Lantern.Api.Data;
using Lantern.Api.Data.Entities;
using Lantern.Api.Domain;
using Lantern.Api.Services.Photos;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Lantern.Api.Services;

public sealed record SubmitInput(byte[] Photo, byte[]? Selfie, double Lat, double Lng, double AccuracyMeters);

/// <param name="Status">"approved" or "rejected"</param>
/// <param name="Reason">Why it was rejected (too_far, gps_inaccurate, photo_reused, photo_rejected, unreadable_image, already_done, not_today, too_many_attempts).</param>
public sealed record SubmissionOutcome(
    string Status,
    string? Reason,
    string Message,
    double? DistanceMeters,
    int? AllowedMeters,
    int PointsAwarded,
    int PointsBefore,
    int PointsTotal,
    int Streak,
    decimal Km,
    string? Summary,
    Guid? SubmissionId);

/// <summary>
/// Turns "I took a photo at the place" into points. The server does all of it: it checks where the player is,
/// checks the photo, and only then awards points, streak and km. The app can no longer write any of those.
/// Cheap checks run first so a bad attempt never costs an AI call.
/// </summary>
public sealed class SubmissionService(
    LanternDbContext db,
    QuestService quests,
    IPhotoStore store,
    IPhotoVerifier verifier,
    IOptions<VerificationOptions> options,
    ILogger<SubmissionService> log)
{
    /// <summary>Photos this similar (out of 64 bits) are treated as the same picture.</summary>
    public const int SamePictureBits = 4;

    /// <summary>How far back to look for a reused photo.</summary>
    public const int ReuseWindowDays = 30;

    /// <returns>Null if the quest does not exist or belongs to someone else.</returns>
    /// <exception cref="VerifierUnavailableException">The photo check could not be done; nothing was recorded, the player can retry.</exception>
    public async Task<SubmissionOutcome?> SubmitAsync(Guid userId, Guid questId, SubmitInput input, CancellationToken ct = default)
    {
        var o = options.Value;
        var quest = await db.DailyQuests.AsNoTracking().Include(q => q.Place)
            .FirstOrDefaultAsync(q => q.Id == questId && q.UserId == userId, ct);
        if (quest is null) return null;

        var profile = await db.GetOrCreateProfileAsync(userId, ct);
        db.Entry(profile).State = EntityState.Detached; // re-read under a lock when points are awarded
        var today = quests.Today;
        var streak = StreakCalculator.Effective(profile.Streak, profile.LastCompletedDate, today);

        SubmissionOutcome Rejected(string reason, string message, double? distance = null, int? allowed = null, string? summary = null, Guid? id = null) =>
            new("rejected", reason, message, distance, allowed, 0, profile.Points, profile.Points, streak, profile.Km, summary, id);

        // 1. cheap checks that need no photo
        if (quest.Status == QuestStatus.Completed)
            return Rejected("already_done", "You already completed this quest.");
        if (quest.LocalDate != today)
            return Rejected("not_today", "This quest is from another day. Open today's quests.");

        var attempts = await db.Submissions.CountAsync(s => s.DailyQuestId == questId, ct);
        if (attempts >= o.MaxAttemptsPerQuest)
            return Rejected("too_many_attempts", $"You've used all {o.MaxAttemptsPerQuest} attempts for this quest today.");

        // 2. where is the player? A weak fix is not an attempt: ask them to wait for a better one.
        if (input.AccuracyMeters > o.MaxAccuracyMeters)
            return Rejected("gps_inaccurate", "Your phone can't tell exactly where you are yet. Wait a few seconds outside and try again.");

        var distance = Geo.DistanceMeters(input.Lat, input.Lng, quest.Place.Lat, quest.Place.Lng);
        var allowed = quest.Place.RadiusMeters + (int)Math.Min(input.AccuracyMeters, o.AccuracyToleranceCapMeters);
        if (distance > allowed)
        {
            var id = await RecordRejectionAsync(userId, questId, "too_far", input, distance, null, ct);
            return Rejected(
                "too_far",
                $"You're about {Math.Round(distance / 10) * 10:0} m from the spot. Get within {allowed} m and try again.",
                distance, allowed, id: id);
        }

        // 3. the photo itself
        ProcessedPhoto photo;
        ProcessedPhoto? selfie = null;
        try
        {
            photo = await PhotoProcessor.ProcessAsync(new MemoryStream(input.Photo), ct);
            if (input.Selfie is { Length: > 0 }) selfie = await PhotoProcessor.ProcessAsync(new MemoryStream(input.Selfie), ct);
        }
        catch (InvalidPhotoException ex)
        {
            return Rejected("unreadable_image", ex.Message, distance, allowed);
        }

        if (await IsReusedAsync(photo, ct))
        {
            var id = await RecordRejectionAsync(userId, questId, "photo_reused", input, distance, null, ct);
            return Rejected("photo_reused", "This photo looks like one that was already used. Take a new photo at the spot.", distance, allowed, id: id);
        }

        // 4. the AI check, with a daily spending cap
        if (verifier.Name == AnthropicPhotoVerifier.VerifierName)
        {
            var startOfDayUtc = today.ToDateTime(TimeOnly.MinValue) - GeorgiaTime.Offset;
            var usedToday = await db.Submissions.CountAsync(s => s.VerifiedBy == verifier.Name && s.CreatedAt >= startOfDayUtc, ct);
            if (usedToday >= o.DailyAiLimit)
            {
                log.LogWarning("Daily AI photo-check limit of {Limit} reached", o.DailyAiLimit);
                throw new VerifierUnavailableException("Photo checking is very busy today. Please try again tomorrow.");
            }
        }

        var verdict = await verifier.VerifyAsync(
            new PhotoCheck(photo.Jpeg, selfie?.Jpeg, quest.Place.TitleEn, quest.Place.TitleKa, quest.Place.Category,
                quest.Place.HintEn, distance, quest.Place.RadiusMeters),
            ct);

        if (!verdict.Approved || verdict.Confidence < o.MinConfidence)
        {
            var id = await RecordRejectionAsync(userId, questId, "photo_rejected", input, distance, verdict, ct);
            var message = string.IsNullOrWhiteSpace(verdict.Summary)
                ? "We couldn't confirm this photo shows the place. Try a clearer photo of the spot."
                : verdict.Summary;
            return Rejected("photo_rejected", message, distance, allowed, verdict.Summary, id);
        }

        return await AwardAsync(userId, quest, input, photo, selfie, verdict, distance, allowed, today, ct);
    }

    private async Task<SubmissionOutcome> AwardAsync(
        Guid userId, DailyQuest quest, SubmitInput input, ProcessedPhoto photo, ProcessedPhoto? selfie,
        PhotoVerdict verdict, double distance, int allowed, DateOnly today, CancellationToken ct)
    {
        var submissionId = Guid.NewGuid();
        var photoKey = await store.SaveAsync(userId, submissionId, "photo", photo.Jpeg, ct);
        var selfieKey = selfie is null ? null : await store.SaveAsync(userId, submissionId, "selfie", selfie.Jpeg, ct);

        try
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);

            // Lock this player's row: two quests approved at the same moment must not overwrite each other's points.
            var profile = await db.Profiles
                .FromSqlInterpolated($"""SELECT * FROM lantern."PlayerProfiles" WHERE "UserId" = {userId} FOR UPDATE""")
                .FirstAsync(ct);

            var now = DateTime.UtcNow;
            var claimed = await db.DailyQuests
                .Where(q => q.Id == quest.Id && q.Status == QuestStatus.Open)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(q => q.Status, QuestStatus.Completed)
                    .SetProperty(q => q.CompletedAt, now), ct);
            if (claimed == 0)
            {
                await tx.RollbackAsync(ct);
                await DeleteQuietlyAsync(photoKey, selfieKey);
                return new SubmissionOutcome("rejected", "already_done", "You already completed this quest.",
                    distance, allowed, 0, profile.Points, profile.Points,
                    StreakCalculator.Effective(profile.Streak, profile.LastCompletedDate, today), profile.Km, null, null);
            }

            var before = profile.Points;
            profile.Points += quest.Points;
            profile.Streak = StreakCalculator.AfterCompletion(profile.Streak, profile.LastCompletedDate, today);
            profile.LastCompletedDate = today;
            profile.Km += Math.Round((decimal)quest.DistanceMeters / 1000m, 1, MidpointRounding.AwayFromZero);

            db.Submissions.Add(new Submission
            {
                Id = submissionId,
                UserId = userId,
                DailyQuestId = quest.Id,
                Status = SubmissionStatus.Approved,
                Lat = input.Lat,
                Lng = input.Lng,
                AccuracyMeters = input.AccuracyMeters,
                DistanceMeters = distance,
                PhotoPath = photoKey,
                SelfiePath = selfieKey,
                Sha256 = photo.Sha256,
                PHash = photo.PHash,
                VerifiedBy = verdict.VerifiedBy,
                Confidence = verdict.Confidence,
                Summary = verdict.Summary,
                CreatedAt = now,
            });
            db.Completions.Add(new Completion { UserId = userId, QuestId = quest.Id.ToString(), Points = quest.Points, CompletedAt = now });

            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);

            return new SubmissionOutcome("approved", null, "Quest complete!", distance, allowed, quest.Points, before,
                profile.Points, profile.Streak, profile.Km, verdict.Summary, submissionId);
        }
        catch
        {
            await DeleteQuietlyAsync(photoKey, selfieKey); // do not leave photos behind for a failed award
            throw;
        }
    }

    /// <summary>True if this picture (or one almost identical) was already approved for any player recently.</summary>
    private async Task<bool> IsReusedAsync(ProcessedPhoto photo, CancellationToken ct)
    {
        var since = DateTime.UtcNow.AddDays(-ReuseWindowDays);
        var known = await db.Submissions.AsNoTracking()
            .Where(s => s.Status == SubmissionStatus.Approved && s.PHash != null && s.CreatedAt >= since)
            .Select(s => new { s.Sha256, s.PHash })
            .Take(20_000)
            .ToListAsync(ct);
        return known.Any(k => k.Sha256 == photo.Sha256 || PerceptualHash.Distance(k.PHash!.Value, photo.PHash) <= SamePictureBits);
    }

    private async Task<Guid> RecordRejectionAsync(
        Guid userId, Guid questId, string reason, SubmitInput input, double distance, PhotoVerdict? verdict,
        CancellationToken ct)
    {
        var submission = new Submission
        {
            UserId = userId,
            DailyQuestId = questId,
            Status = SubmissionStatus.Rejected,
            RejectReason = reason,
            Lat = input.Lat,
            Lng = input.Lng,
            AccuracyMeters = input.AccuracyMeters,
            DistanceMeters = distance,
            VerifiedBy = verdict?.VerifiedBy,
            Confidence = verdict?.Confidence,
            Summary = verdict?.Summary,
        };
        db.Submissions.Add(submission);
        await db.SaveChangesAsync(ct);
        return submission.Id;
    }

    private async Task DeleteQuietlyAsync(params string?[] keys)
    {
        foreach (var key in keys.Where(k => k is not null))
        {
            try { await store.DeleteAsync(key!); }
            catch (Exception ex) { log.LogWarning(ex, "Could not delete stored photo {Key}", key); }
        }
    }
}
