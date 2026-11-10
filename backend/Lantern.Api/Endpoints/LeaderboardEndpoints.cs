using Lantern.Api.Data;
using Lantern.Api.Domain;
using Lantern.Api.Dtos;
using Microsoft.EntityFrameworkCore;

namespace Lantern.Api.Endpoints;

public static class LeaderboardEndpoints
{
    public static void MapLeaderboardEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/leaderboard", GetLeaderboard).WithTags("Leaderboard").AllowAnonymous();
    }

    /// <summary>Top 100 players, best first. Only players with a nickname and at least 1 point appear.</summary>
    private static async Task<IResult> GetLeaderboard(LanternDbContext db, string? city, CancellationToken ct)
    {
        if (city is not null && !Cities.IsKnown(city))
            return Results.Problem(statusCode: 400, title: "Unknown city.");

        var query = db.Profiles.AsNoTracking().Where(p => p.Nickname != null && p.Points > 0);
        if (city is not null) query = query.Where(p => p.CityId == city);

        var entries = await query
            .OrderByDescending(p => p.Points)
            .ThenBy(p => p.Nickname)
            .Take(100)
            .Select(p => new LeaderboardEntryDto(p.Nickname!, p.CityId, p.Points, p.Streak))
            .ToListAsync(ct);

        return Results.Ok(entries);
    }
}
