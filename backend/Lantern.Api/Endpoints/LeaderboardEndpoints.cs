using Lantern.Api.Dtos;
using Lantern.Api.Services;

namespace Lantern.Api.Endpoints;

public static class LeaderboardEndpoints
{
    public static void MapLeaderboardEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/leaderboard").WithTags("Leaderboard").AllowAnonymous();
        group.MapGet("", GetLeaderboard);
        group.MapGet("/info", GetInfo);
    }

    /// <summary>Top 100, best first. <c>scope</c> is all (default), week or season. A season board with no season running answers 404.</summary>
    private static async Task<IResult> GetLeaderboard(LeaderboardService board, string? scope, CancellationToken ct)
    {
        if (!Enum.TryParse<BoardScope>(scope ?? "all", ignoreCase: true, out var parsed) || !Enum.IsDefined(parsed))
            return Results.Problem(statusCode: 400, title: "Unknown scope. Use all, week or season.");

        var entries = await board.GetAsync(parsed, ct);
        return entries is null ? Results.Problem(statusCode: 404, title: "There is no season right now.") : Results.Ok(entries);
    }

    /// <summary>What the ranking screen needs to label its tabs: this week's dates and the running season, if any.</summary>
    private static async Task<IResult> GetInfo(LeaderboardService board, CancellationToken ct)
    {
        var (from, to) = board.Week();
        var season = await board.CurrentSeasonAsync(ct);
        return Results.Ok(new LeaderboardInfoResponse(
            board.Today.ToString("yyyy-MM-dd"), from.ToString("yyyy-MM-dd"), to.ToString("yyyy-MM-dd"),
            season is null ? null : board.ToDto(season)));
    }
}
