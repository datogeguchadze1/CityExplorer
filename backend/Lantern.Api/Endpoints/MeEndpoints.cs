using System.Security.Claims;
using Lantern.Api.Auth;
using Lantern.Api.Data;
using Lantern.Api.Domain;
using Lantern.Api.Dtos;
using Lantern.Api.Services;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Lantern.Api.Endpoints;

public static class MeEndpoints
{
    public static void MapMeEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/me").WithTags("Me").RequireAuthorization();
        group.MapGet("", GetMe);
        group.MapPut("/settings", PutSettings);
        group.MapPut("/nickname", PutNickname);
    }

    private static async Task<IResult> GetMe(
        ClaimsPrincipal principal, LanternDbContext db, QuestService quests, CancellationToken ct)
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
            userId, account.Email ?? "", profile.Nickname, profile.CityId, profile.Points,
            StreakCalculator.Effective(profile.Streak, profile.LastCompletedDate, quests.Today),
            profile.Km, profile.Onboarded, completed, principal.IsInRole(Roles.Admin)));
    }

    /// <summary>
    /// The only game-related thing the app may save about itself. Points, streak, km and completed quests are
    /// written by the server when a photo is approved, never by the app.
    /// </summary>
    private static async Task<IResult> PutSettings(
        SettingsRequest request, ClaimsPrincipal principal, LanternDbContext db, CancellationToken ct)
    {
        if (principal.GetUserId() is not { } userId) return Results.Unauthorized();

        if (!Cities.IsKnown(request.CityId))
            return Results.Problem(statusCode: 400, title: "Unknown city.");

        var profile = await db.GetOrCreateProfileAsync(userId, ct);
        profile.CityId = request.CityId!;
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
}
