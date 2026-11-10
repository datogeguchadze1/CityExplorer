using Lantern.Api.Auth;
using Lantern.Api.Data;
using Lantern.Api.Data.Entities;
using Lantern.Api.Dtos;
using Microsoft.EntityFrameworkCore;

namespace Lantern.Api.Endpoints;

public static class TourEndpoints
{
    public static void MapTourEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/tours").WithTags("Tours").AllowAnonymous();
        group.MapGet("", ListTours);
        group.MapGet("/{slug}", GetTour);
    }

    /// <summary>Places this player has already photographed (an approved submission for a quest at that place).</summary>
    private static async Task<HashSet<Guid>> VisitedPlacesAsync(LanternDbContext db, Guid? userId, CancellationToken ct)
    {
        if (userId is null) return [];
        var ids = await db.Submissions.AsNoTracking()
            .Where(s => s.UserId == userId && s.Status == SubmissionStatus.Approved)
            .Select(s => s.DailyQuest.PlaceId)
            .Distinct()
            .ToListAsync(ct);
        return ids.ToHashSet();
    }

    private static async Task<IResult> ListTours(LanternDbContext db, System.Security.Claims.ClaimsPrincipal principal, CancellationToken ct)
    {
        var tours = await db.Tours.AsNoTracking()
            .Where(t => t.IsActive)
            .OrderBy(t => t.SortOrder)
            .Select(t => new { t.Slug, t.TitleKa, t.TitleEn, t.DescriptionKa, t.DescriptionEn, t.EstimatedMinutes, Places = t.Stops.Select(s => s.PlaceId).ToList() })
            .ToListAsync(ct);
        var visited = await VisitedPlacesAsync(db, principal.GetUserId(), ct);

        return Results.Ok(tours.Select(t => new TourSummaryDto(
            t.Slug, new Localized(t.TitleKa, t.TitleEn), new Localized(t.DescriptionKa, t.DescriptionEn),
            t.EstimatedMinutes, t.Places.Count, t.Places.Count(visited.Contains))).ToList());
    }

    private static async Task<IResult> GetTour(string slug, LanternDbContext db, System.Security.Claims.ClaimsPrincipal principal, CancellationToken ct)
    {
        var tour = await db.Tours.AsNoTracking()
            .Include(t => t.Stops.OrderBy(s => s.Position)).ThenInclude(s => s.Place)
            .FirstOrDefaultAsync(t => t.Slug == slug && t.IsActive, ct);
        if (tour is null) return Results.NotFound();

        var visited = await VisitedPlacesAsync(db, principal.GetUserId(), ct);
        var stops = tour.Stops
            .Where(s => s.Place.IsActive)
            .Select(s => new TourStopDto(s.Position, s.Place.ToDto(), visited.Contains(s.PlaceId)))
            .ToList();

        return Results.Ok(new TourDto(
            tour.Slug, new Localized(tour.TitleKa, tour.TitleEn), new Localized(tour.DescriptionKa, tour.DescriptionEn),
            tour.EstimatedMinutes, stops));
    }
}
