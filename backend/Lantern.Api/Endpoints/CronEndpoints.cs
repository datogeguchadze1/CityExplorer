using System.Security.Cryptography;
using System.Text;
using Lantern.Api.Services;

namespace Lantern.Api.Endpoints;

/// <summary>
/// Work that must happen even when nobody is playing. A container on Vercel is paused between requests, so a timer inside
/// the app would not fire; Vercel's scheduler (see "crons" in vercel.json) calls these addresses instead.
/// </summary>
public static class CronEndpoints
{
    public static void MapCronEndpoints(this IEndpointRouteBuilder app) =>
        app.MapGet("/api/cron/retention", RunRetention).WithTags("Cron").AllowAnonymous(); // guarded by the secret below

    /// <summary>Clears photos and raw positions that are past the retention period.</summary>
    private static async Task<IResult> RunRetention(HttpContext http, IConfiguration config, RetentionJob job, CancellationToken ct)
    {
        if (!IsScheduler(http, config["CRON_SECRET"])) return Results.Unauthorized();
        return Results.Ok(new { cleared = await job.RunOnceAsync(ct) });
    }

    /// <summary>Vercel sends "Authorization: Bearer {CRON_SECRET}". Without a configured secret nobody gets in.</summary>
    private static bool IsScheduler(HttpContext http, string? secret) =>
        !string.IsNullOrWhiteSpace(secret) && CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(http.Request.Headers.Authorization.ToString()),
            Encoding.UTF8.GetBytes($"Bearer {secret}"));
}
