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
        group.MapGet("/export", ExportData);
        group.MapDelete("", DeleteAccount);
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
    /// <summary>Everything we hold about the player, as a download.</summary>
    private static async Task<IResult> ExportData(
        ClaimsPrincipal principal, AccountService accounts, HttpContext http, CancellationToken ct)
    {
        if (principal.GetUserId() is not { } userId) return Results.Unauthorized();
        var data = await accounts.ExportAsync(userId, ct);
        if (data is null) return Results.Unauthorized();
        http.Response.Headers.CacheControl = "private, no-store";
        return Results.Json(data, new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web) { WriteIndented = true },
            statusCode: 200, contentType: "application/json");
    }

    /// <summary>Deletes the account for good. Needs the word DELETE (and the password, if the account has one).</summary>
    private static async Task<IResult> DeleteAccount(
        [Microsoft.AspNetCore.Mvc.FromBody(EmptyBodyBehavior = Microsoft.AspNetCore.Mvc.ModelBinding.EmptyBodyBehavior.Allow)] DeleteAccountRequest? request, ClaimsPrincipal principal, Microsoft.AspNetCore.Identity.UserManager<Lantern.Api.Data.Entities.AppUser> users,
        AccountService accounts, RefreshService refresh, HttpContext http, CancellationToken ct)
    {
        if (principal.GetUserId() is not { } userId) return Results.Unauthorized();
        if (!string.Equals(request?.Confirm, "DELETE", StringComparison.Ordinal))
            return Results.Problem(statusCode: 400, title: "Type DELETE to confirm.");

        var user = await users.FindByIdAsync(userId.ToString());
        if (user is null) return Results.Unauthorized();
        if (await users.HasPasswordAsync(user) && (string.IsNullOrEmpty(request?.Password) || !await users.CheckPasswordAsync(user, request.Password)))
            return Results.Problem(statusCode: 403, title: "That password is not right.");

        var result = await accounts.DeleteAsync(user, ct);
        if (!result.Succeeded)
            return Results.Problem(statusCode: 500, title: "Could not delete the account. Try again.");
        refresh.ClearCookie(http);
        return Results.NoContent();
    }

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
