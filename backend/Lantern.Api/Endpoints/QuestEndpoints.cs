using System.Security.Claims;
using Lantern.Api.Auth;
using Lantern.Api.Data;
using Lantern.Api.Domain;
using Lantern.Api.Dtos;
using Lantern.Api.Services;

namespace Lantern.Api.Endpoints;

public static class QuestEndpoints
{
    public static void MapQuestEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/quests").WithTags("Quests").RequireAuthorization();
        group.MapGet("/today", Today);
    }

    /// <summary>
    /// The player's three quests for today (Georgian date). The first call of the day chooses them from real
    /// places near <c>lat/lng</c>; later calls return the same ones. Without a position the city centre is used.
    /// </summary>
    private static async Task<IResult> Today(
        double? lat, double? lng, ClaimsPrincipal principal, LanternDbContext db,
        QuestService quests, CancellationToken ct)
    {
        if (principal.GetUserId() is not { } userId) return Results.Unauthorized();

        double useLat, useLng;
        if (lat is null || lng is null)
        {
            var city = Cities.Get((await db.GetOrCreateProfileAsync(userId, ct)).CityId);
            (useLat, useLng) = (city.Lat, city.Lng);
        }
        else
        {
            if (!Geo.IsValid(lat.Value, lng.Value))
                return Results.Problem(statusCode: 400, title: "That position is not valid.");
            (useLat, useLng) = (lat.Value, lng.Value);
        }

        var today = await quests.GetOrCreateTodayAsync(userId, useLat, useLng, ct);
        var items = today
            .Select(q => new QuestDto(
                q.Id,
                q.Difficulty.ToString().ToLowerInvariant(),
                q.Points,
                q.Status.ToString().ToLowerInvariant(),
                (int)Math.Round(Geo.DistanceMeters(useLat, useLng, q.Place.Lat, q.Place.Lng)),
                q.Place.ToDto()))
            .ToList();

        return Results.Ok(new TodayQuestsResponse(quests.Today.ToString("yyyy-MM-dd"), items));
    }
}
