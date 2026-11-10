using System.Security.Claims;
using Lantern.Api.Auth;
using Lantern.Api.Data;
using Lantern.Api.Data.Entities;
using Lantern.Api.Domain;
using Lantern.Api.Dtos;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Lantern.Api.Endpoints;

public static class MeEndpoints
{
    public static void MapMeEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/me").WithTags("Me").RequireAuthorization();
        group.MapGet("", GetMe);
        group.MapPut("/progress", PutProgress);
        group.MapPut("/nickname", PutNickname);
        group.MapPost("/completions", PostCompletions);
    }

    private static async Task<IResult> GetMe(ClaimsPrincipal principal, LanternDbContext db, CancellationToken ct)
    {
        if (principal.GetUserId() is not { } userId) return Results.Unauthorized();

        var account = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId, ct);
        if (account is null) return Results.Unauthorized(); // account was deleted but the token is still valid

        var profile = await db.GetOrCreateProfileAsync(userId, ct);
        var completed = await db.Completions.AsNoTracking()
            .Where(c => c.UserId == userId)
            .OrderBy(c => c.CompletedAt)
            .Select(c => c.QuestId)
            .ToListAsync(ct);

        return Results.Ok(new MeResponse(
            userId, account.Email ?? "", profile.Nickname, profile.CityId, profile.Points, profile.Streak,
            profile.Km, profile.Days, profile.Onboarded, profile.Unlocked, completed,
            principal.IsInRole(Roles.Admin)));
    }

    private static async Task<IResult> PutProgress(
        ProgressRequest request, ClaimsPrincipal principal, LanternDbContext db, CancellationToken ct)
    {
        if (principal.GetUserId() is not { } userId) return Results.Unauthorized();

        if (!Cities.IsKnown(request.CityId))
            return Results.Problem(statusCode: 400, title: "Unknown city.");
        if (request.Points is < 0 or > 1_000_000 || request.Streak is < 0 or > 10_000 || request.Km is < 0 or > 100_000)
            return Results.Problem(statusCode: 400, title: "Progress numbers are out of range.");

        var days = request.Days ?? [];
        if (days.Count > 31 || days.Any(d => d is < 1 or > 31))
            return Results.Problem(statusCode: 400, title: "Days must be numbers from 1 to 31.");

        var unlocked = request.Unlocked ?? [];
        if (unlocked.Count > 32 || unlocked.Any(u => string.IsNullOrWhiteSpace(u) || u.Length > 64))
            return Results.Problem(statusCode: 400, title: "Unlocked list is invalid.");

        var profile = await db.GetOrCreateProfileAsync(userId, ct);
        profile.CityId = request.CityId!;
        profile.Points = request.Points;
        profile.Streak = request.Streak;
        profile.Km = Math.Round(request.Km, 1, MidpointRounding.AwayFromZero);
        profile.Days = days.Distinct().Order().ToList();
        profile.Unlocked = unlocked.Distinct().ToList();
        profile.Onboarded = request.Onboarded;
        await db.SaveChangesAsync(ct);
        return Results.NoContent();
    }

    private static bool IsUniqueViolation(DbUpdateException ex) =>
        ex.InnerException is SqlException { Number: 2601 or 2627 };

    private static async Task<IResult> PutNickname(
        NicknameRequest request, ClaimsPrincipal principal, LanternDbContext db, CancellationToken ct)
    {
        if (principal.GetUserId() is not { } userId) return Results.Unauthorized();

        var nickname = NicknameRules.Normalize(request.Nickname ?? "");
        if (!NicknameRules.IsValid(nickname))
            return Results.Problem(statusCode: 400, title: "Use 3 to 20 letters, numbers, spaces or underscores.");

        // Friendly pre-check (case-insensitive under SQL Server's default collation); the unique index is the real guard.
        if (await db.Profiles.AnyAsync(p => p.Nickname == nickname && p.UserId != userId, ct))
            return Results.Problem(statusCode: 409, title: "That nickname is taken.");

        var profile = await db.GetOrCreateProfileAsync(userId, ct);
        profile.Nickname = nickname;
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex))
        {
            return Results.Problem(statusCode: 409, title: "That nickname is taken.");
        }
        return Results.Ok(new NicknameResponse(nickname));
    }

    private static async Task<IResult> PostCompletions(
        CompletionsRequest request, ClaimsPrincipal principal, LanternDbContext db, CancellationToken ct)
    {
        if (principal.GetUserId() is not { } userId) return Results.Unauthorized();

        var items = request.Items ?? [];
        if (items.Count is 0 or > 50)
            return Results.Problem(statusCode: 400, title: "Send between 1 and 50 completions.");
        if (items.Any(i => !QuestIds.IsValid(i.QuestId)))
            return Results.Problem(statusCode: 400, title: "A quest id is invalid.");

        var wanted = items
            .GroupBy(i => i.QuestId!)
            .Select(g => (QuestId: g.Key, Points: Math.Clamp(g.First().Points, 1, 3)))
            .ToList();

        var existing = await db.Completions
            .Where(c => c.UserId == userId && wanted.Select(w => w.QuestId).Contains(c.QuestId))
            .Select(c => c.QuestId)
            .ToListAsync(ct);

        foreach (var (questId, points) in wanted.Where(w => !existing.Contains(w.QuestId)))
            db.Completions.Add(new Completion { UserId = userId, QuestId = questId, Points = points });

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex))
        {
            // Two requests raced to record the same quest; the quest is recorded either way.
        }

        // Today's quests are identified by their id; mark the player's own matching ones as done.
        var questIds = wanted
            .Select(w => Guid.TryParse(w.QuestId, out var parsed) ? parsed : (Guid?)null)
            .OfType<Guid>()
            .ToList();
        if (questIds.Count > 0)
        {
            var now = DateTime.UtcNow;
            await db.DailyQuests
                .Where(q => q.UserId == userId && questIds.Contains(q.Id) && q.Status == QuestStatus.Open)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(q => q.Status, QuestStatus.Completed)
                    .SetProperty(q => q.CompletedAt, now), ct);
        }
        return Results.NoContent();
    }
}
