using System.Security.Cryptography;
using System.Text;
using Lantern.Api.Data;
using Lantern.Api.Data.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Lantern.Api.Auth;

/// <summary>
/// Long-lived sign-in kept in an httpOnly cookie (JavaScript cannot read it, so a script injected into the page cannot steal it),
/// swapped for a new one every time it is used. The short-lived access token is what the app sends with each request.
/// </summary>
public sealed class RefreshService(
    LanternDbContext db, UserManager<AppUser> users, IConfiguration config, TimeProvider clock, ILogger<RefreshService> log)
{
    public const string CookieName = "lantern.rt";

    /// <summary>A token used a second time within this window is a second tab racing the first, not a thief.</summary>
    public static readonly TimeSpan Grace = TimeSpan.FromSeconds(20);

    private int Days => config.GetValue("Auth:RefreshDays", 30);

    public static string Hash(string token) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    private static string NewToken() => Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))
        .Replace('+', '-').Replace('/', '_').TrimEnd('=');

    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    /// <summary>Starts a session for the player and sets the cookie on the response.</summary>
    public async Task IssueAsync(AppUser user, HttpContext http, CancellationToken ct = default)
    {
        var raw = NewToken();
        db.RefreshTokens.Add(new RefreshToken
        {
            UserId = user.Id,
            TokenHash = Hash(raw),
            CreatedAt = Now,
            ExpiresAt = Now.AddDays(Days),
            UserAgent = Truncate(http.Request.Headers.UserAgent.ToString(), 200),
        });
        await db.SaveChangesAsync(ct);
        SetCookie(http, raw);
    }

    /// <summary>
    /// Swaps the cookie's token for a new one and returns the player. Null (and the cookie is cleared) if it is unknown,
    /// expired or was already used. Using an old token again after the grace window means it may have been copied, so
    /// every session of that player is ended.
    /// </summary>
    public async Task<AppUser?> RotateAsync(HttpContext http, CancellationToken ct = default)
    {
        var raw = http.Request.Cookies[CookieName];
        if (string.IsNullOrEmpty(raw))
        {
            return null;
        }

        var hash = Hash(raw);
        var token = await db.RefreshTokens.FirstOrDefaultAsync(t => t.TokenHash == hash, ct);
        if (token is null || token.ExpiresAt <= Now)
        {
            ClearCookie(http);
            return null;
        }

        if (token.RevokedAt is { } revokedAt)
        {
            var withinGrace = token.Rotated && Now - revokedAt <= Grace;
            if (!withinGrace)
            {
                if (token.Rotated)
                {
                    log.LogWarning("A used refresh token was presented again for user {UserId}; ending all their sessions", token.UserId);
                    await RevokeAllAsync(token.UserId, ct);
                }
                ClearCookie(http);
                return null;
            }
        }
        else
        {
            token.RevokedAt = Now;
            token.Rotated = true;
            await db.SaveChangesAsync(ct);
        }

        var user = await users.FindByIdAsync(token.UserId.ToString());
        if (user is null)
        {
            ClearCookie(http);
            return null;
        }
        await IssueAsync(user, http, ct);
        return user;
    }

    /// <summary>Signs out this browser: the token stops working and the cookie is removed.</summary>
    public async Task RevokeCurrentAsync(HttpContext http, CancellationToken ct = default)
    {
        var raw = http.Request.Cookies[CookieName];
        if (!string.IsNullOrEmpty(raw))
        {
            var hash = Hash(raw);
            await db.RefreshTokens.Where(t => t.TokenHash == hash && t.RevokedAt == null)
                .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAt, Now), ct);
        }
        ClearCookie(http);
    }

    public Task RevokeAllAsync(Guid userId, CancellationToken ct = default) =>
        db.RefreshTokens.Where(t => t.UserId == userId && t.RevokedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAt, Now), ct);

    private void SetCookie(HttpContext http, string raw) =>
        http.Response.Cookies.Append(CookieName, raw, Options(http, Now.AddDays(Days)));

    public void ClearCookie(HttpContext http) =>
        http.Response.Cookies.Delete(CookieName, Options(http, null));

    // Path is limited to the auth endpoints, so the cookie is not sent with every API call.
    // Lax: sent when the app (same site, e.g. app.example.com and api.example.com) calls the API, not from other sites.
    private static CookieOptions Options(HttpContext http, DateTime? expires) => new()
    {
        HttpOnly = true,
        Secure = http.Request.IsHttps,
        SameSite = SameSiteMode.Lax,
        Path = "/api/auth",
        Expires = expires is null ? null : new DateTimeOffset(DateTime.SpecifyKind(expires.Value, DateTimeKind.Utc)),
    };

    private static string Truncate(string value, int max) => value.Length <= max ? value : value[..max];
}
