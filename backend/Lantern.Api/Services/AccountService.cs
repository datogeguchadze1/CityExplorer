using Lantern.Api.Data;
using Lantern.Api.Data.Entities;
using Lantern.Api.Services.Photos;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Lantern.Api.Services;

/// <summary>A player's right to take their data with them and to be forgotten.</summary>
public sealed class AccountService(
    LanternDbContext db, UserManager<AppUser> users, IPhotoStore store, ILogger<AccountService> log)
{
    /// <summary>Everything we hold about the player, as a plain object to serialise (no password hash, no other players' data).</summary>
    public async Task<object?> ExportAsync(Guid userId, CancellationToken ct = default)
    {
        var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId, ct);
        if (user is null) return null;

        var profile = await db.Profiles.AsNoTracking().FirstOrDefaultAsync(p => p.UserId == userId, ct);
        var quests = await db.DailyQuests.AsNoTracking().Include(q => q.Place)
            .Where(q => q.UserId == userId).OrderBy(q => q.LocalDate).ToListAsync(ct);
        var submissions = await db.Submissions.AsNoTracking()
            .Where(s => s.UserId == userId).OrderBy(s => s.CreatedAt).ToListAsync(ct);
        var completions = await db.Completions.AsNoTracking()
            .Where(c => c.UserId == userId).OrderBy(c => c.CompletedAt).ToListAsync(ct);

        return new
        {
            exportedAt = DateTime.UtcNow,
            account = new { id = user.Id, email = user.Email, emailConfirmed = user.EmailConfirmed },
            profile = profile is null ? null : new
            {
                profile.Nickname, profile.CityId, profile.Points, profile.Streak, profile.Km,
                profile.LastCompletedDate, profile.Onboarded, profile.CreatedAt,
            },
            quests = quests.Select(q => new
            {
                q.Id, date = q.LocalDate, difficulty = q.Difficulty.ToString(), q.Points, status = q.Status.ToString(),
                q.CompletedAt, place = q.Place.TitleEn,
            }),
            completions = completions.Select(c => new { c.QuestId, c.Points, c.CompletedAt }),
            submissions = submissions.Select(s => new
            {
                s.Id, s.DailyQuestId, status = s.Status.ToString(), s.RejectReason, s.CreatedAt,
                s.Lat, s.Lng, s.AccuracyMeters, s.DistanceMeters, s.VerifiedBy, s.Confidence, s.Summary,
                hasPhoto = s.PhotoPath != null, hasSelfie = s.SelfiePath != null,
            }),
        };
    }

    /// <summary>Deletes the account and everything tied to it, including the stored photos.</summary>
    public async Task<IdentityResult> DeleteAsync(AppUser user, CancellationToken ct = default)
    {
        var userId = user.Id;
        var keys = await db.Submissions.AsNoTracking()
            .Where(s => s.UserId == userId)
            .Select(s => new { s.PhotoPath, s.SelfiePath })
            .ToListAsync(ct);

        await using (var tx = await db.Database.BeginTransactionAsync(ct))
        {
            // Submissions first: they point at the user with "restrict", so the user cannot go while they exist.
            await db.Submissions.Where(s => s.UserId == userId).ExecuteDeleteAsync(ct);
            await db.DailyQuests.Where(q => q.UserId == userId).ExecuteDeleteAsync(ct);
            await db.Completions.Where(c => c.UserId == userId).ExecuteDeleteAsync(ct);
            await db.Profiles.Where(p => p.UserId == userId).ExecuteDeleteAsync(ct);
            await db.RefreshTokens.Where(t => t.UserId == userId).ExecuteDeleteAsync(ct);
            var result = await users.DeleteAsync(user);
            if (!result.Succeeded)
            {
                await tx.RollbackAsync(ct);
                return result;
            }
            await tx.CommitAsync(ct);
        }

        foreach (var key in keys.SelectMany(k => new[] { k.PhotoPath, k.SelfiePath }).Where(k => k is not null))
        {
            try { await store.DeleteAsync(key!, ct); }
            catch (Exception ex) { log.LogWarning(ex, "Could not delete stored photo {Key} of a deleted account", key); }
        }
        return IdentityResult.Success;
    }
}

public sealed class RetentionOptions
{
    /// <summary>Photos and raw GPS positions are removed this many days after a submission. 0 keeps them forever.</summary>
    public int PhotoDays { get; set; } = 90;
}

/// <summary>Removes photos and raw positions once they are older than the retention period (the points stay).</summary>
public sealed class RetentionJob(
    LanternDbContext db, IPhotoStore store, IOptions<RetentionOptions> options, TimeProvider clock, ILogger<RetentionJob> log)
{
    public async Task<int> RunOnceAsync(CancellationToken ct = default)
    {
        var days = options.Value.PhotoDays;
        if (days <= 0) return 0;
        var cutoff = clock.GetUtcNow().UtcDateTime.AddDays(-days);

        var old = await db.Submissions
            .Where(s => s.CreatedAt < cutoff && (s.PhotoPath != null || s.SelfiePath != null || s.Lat != null))
            .OrderBy(s => s.CreatedAt)
            .Take(500)
            .ToListAsync(ct);

        foreach (var s in old)
        {
            foreach (var key in new[] { s.PhotoPath, s.SelfiePath }.Where(k => k is not null))
            {
                try { await store.DeleteAsync(key!, ct); }
                catch (Exception ex) { log.LogWarning(ex, "Could not delete expired photo {Key}", key); }
            }
            s.PhotoPath = null;
            s.SelfiePath = null;
            s.Lat = null;
            s.Lng = null;
            s.AccuracyMeters = null;
        }
        await db.SaveChangesAsync(ct);
        if (old.Count > 0) log.LogInformation("Retention: cleared photos and positions of {Count} old submissions", old.Count);
        return old.Count;
    }
}

/// <summary>
/// Real player traffic "nudges" this; the clean-up then runs at most once a day, while the database is awake anyway.
/// It never wakes the database on a timer: the free Azure SQL offer pauses after an hour of quiet and only allows about
/// 55 awake hours a month, so a timer would spend that allowance on its own.
/// </summary>
public sealed class RetentionTrigger
{
    private readonly SemaphoreSlim _signal = new(0, 1);

    public void Nudge()
    {
        if (_signal.CurrentCount == 0)
        {
            try { _signal.Release(); } catch (SemaphoreFullException) { /* already nudged */ }
        }
    }

    public Task WaitAsync(CancellationToken ct) => _signal.WaitAsync(ct);
}

public sealed class RetentionWorker(
    IServiceScopeFactory scopes, RetentionTrigger trigger, TimeProvider clock, ILogger<RetentionWorker> log) : BackgroundService
{
    public static readonly TimeSpan Interval = TimeSpan.FromHours(24);
    private DateTimeOffset? _lastRun;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await trigger.WaitAsync(stoppingToken).ConfigureAwait(false);
                var now = clock.GetUtcNow();
                if (_lastRun is { } last && now - last < Interval) continue;
                _lastRun = now;
                using var scope = scopes.CreateScope();
                await scope.ServiceProvider.GetRequiredService<RetentionJob>().RunOnceAsync(stoppingToken);
            }
            catch (OperationCanceledException) { return; }
            catch (Exception ex) { log.LogError(ex, "Retention run failed"); }
        }
    }
}
