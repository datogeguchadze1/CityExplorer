using Lantern.Api.Auth;
using Lantern.Api.Data;
using Lantern.Api.Data.Entities;
using Lantern.Api.Domain;
using Lantern.Api.Dtos;
using Lantern.Api.Services;
using Microsoft.EntityFrameworkCore;

namespace Lantern.Api.Endpoints;

public static class AdminEndpoints
{
    public static readonly string[] Categories =
        ["landmark", "viewpoint", "art", "culture", "history", "nature", "food", "architecture", "other"];

    public static void MapAdminEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/admin").WithTags("Admin").RequireAuthorization(Policies.Admin);
        group.MapGet("/places", ListPlaces);
        group.MapPost("/places", CreatePlace);
        group.MapPut("/places/{id:guid}", UpdatePlace);
        group.MapDelete("/places/{id:guid}", DeactivatePlace);
        group.MapPost("/places/import-osm", ImportOsm);
    }

    private static async Task<IResult> ListPlaces(
        LanternDbContext db, string? city, string? source, string? q, bool? active, int? skip, int? take, CancellationToken ct)
    {
        var query = db.Places.AsNoTracking().AsQueryable();
        if (!string.IsNullOrEmpty(city)) query = query.Where(p => p.CityId == city);
        if (Enum.TryParse<PlaceSource>(source, ignoreCase: true, out var src)) query = query.Where(p => p.Source == src);
        if (active is not null) query = query.Where(p => p.IsActive == active);
        if (!string.IsNullOrWhiteSpace(q)) query = query.Where(p => p.TitleEn.Contains(q) || p.TitleKa.Contains(q));

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(p => p.Source == PlaceSource.Curated).ThenBy(p => p.TitleEn)
            .Skip(Math.Max(0, skip ?? 0)).Take(Math.Clamp(take ?? 100, 1, 200))
            .ToListAsync(ct);
        return Results.Ok(new AdminPlacesResponse(total, items.Select(p => p.ToAdminDto()).ToList()));
    }

    /// <summary>Returns the problems with a request, or an empty list if it is fine.</summary>
    internal static List<string> Validate(PlaceUpsertRequest r)
    {
        var errors = new List<string>();
        if (!Cities.IsKnown(r.CityId)) errors.Add("Choose a known city.");
        if (string.IsNullOrWhiteSpace(r.TitleEn) && string.IsNullOrWhiteSpace(r.TitleKa)) errors.Add("Give the place a title (English or Georgian).");
        if ((r.TitleEn?.Length ?? 0) > 200 || (r.TitleKa?.Length ?? 0) > 200) errors.Add("Titles are limited to 200 characters.");
        if ((r.DescriptionEn?.Length ?? 0) > 1000 || (r.DescriptionKa?.Length ?? 0) > 1000) errors.Add("Descriptions are limited to 1000 characters.");
        if ((r.HintEn?.Length ?? 0) > 400 || (r.HintKa?.Length ?? 0) > 400) errors.Add("Hints are limited to 400 characters.");
        if (r.Category is null || !Categories.Contains(r.Category)) errors.Add($"Category must be one of: {string.Join(", ", Categories)}.");
        if (!Geo.IsValid(r.Lat, r.Lng)) errors.Add("Latitude/longitude are not valid.");
        if (r.RadiusMeters is < 20 or > 500) errors.Add("Radius must be between 20 and 500 meters.");
        return errors;
    }

    private static void Apply(Place place, PlaceUpsertRequest r)
    {
        var titleEn = (r.TitleEn ?? "").Trim();
        var titleKa = (r.TitleKa ?? "").Trim();
        place.CityId = r.CityId!;
        place.TitleEn = titleEn.Length > 0 ? titleEn : titleKa;
        place.TitleKa = titleKa.Length > 0 ? titleKa : titleEn;
        place.DescriptionEn = (r.DescriptionEn ?? "").Trim();
        place.DescriptionKa = (r.DescriptionKa ?? "").Trim();
        place.HintEn = (r.HintEn ?? "").Trim();
        place.HintKa = (r.HintKa ?? "").Trim();
        place.Category = r.Category!;
        place.Lat = r.Lat;
        place.Lng = r.Lng;
        place.RadiusMeters = r.RadiusMeters;
        place.IsActive = r.IsActive;
        place.UpdatedAt = DateTime.UtcNow;
    }

    private static async Task<IResult> CreatePlace(PlaceUpsertRequest request, LanternDbContext db, CancellationToken ct)
    {
        var errors = Validate(request);
        if (errors.Count > 0) return Results.Problem(statusCode: 400, title: "The place is not valid.", detail: string.Join(" ", errors));

        var place = new Place { Source = PlaceSource.Curated };
        Apply(place, request);
        db.Places.Add(place);
        await db.SaveChangesAsync(ct);
        return Results.Created($"/api/admin/places/{place.Id}", place.ToAdminDto());
    }

    private static async Task<IResult> UpdatePlace(Guid id, PlaceUpsertRequest request, LanternDbContext db, CancellationToken ct)
    {
        var errors = Validate(request);
        if (errors.Count > 0) return Results.Problem(statusCode: 400, title: "The place is not valid.", detail: string.Join(" ", errors));

        var place = await db.Places.FirstOrDefaultAsync(p => p.Id == id, ct);
        if (place is null) return Results.NotFound();

        Apply(place, request);
        if (place.Source == PlaceSource.Osm) place.EditedByAdmin = true; // keep the import from overwriting this edit
        await db.SaveChangesAsync(ct);
        return Results.Ok(place.ToAdminDto());
    }

    /// <summary>Places are never deleted (past quests point at them); they are switched off instead.</summary>
    private static async Task<IResult> DeactivatePlace(Guid id, LanternDbContext db, CancellationToken ct)
    {
        var place = await db.Places.FirstOrDefaultAsync(p => p.Id == id, ct);
        if (place is null) return Results.NotFound();
        place.IsActive = false;
        place.UpdatedAt = DateTime.UtcNow;
        if (place.Source == PlaceSource.Osm) place.EditedByAdmin = true; // stay off even after a re-import
        await db.SaveChangesAsync(ct);
        return Results.NoContent();
    }

    private static async Task<IResult> ImportOsm(string city, OsmImporter importer, ILogger<OsmImporter> log, CancellationToken ct)
    {
        if (!Cities.IsKnown(city)) return Results.Problem(statusCode: 400, title: "Unknown city.");
        try
        {
            return Results.Ok(await importer.ImportAsync(city, ct));
        }
        catch (HttpRequestException ex)
        {
            log.LogWarning(ex, "OpenStreetMap import for {City} failed", city);
            return Results.Problem(statusCode: 502, title: "OpenStreetMap did not answer. Try again in a minute.");
        }
        catch (TaskCanceledException) when (!ct.IsCancellationRequested)
        {
            return Results.Problem(statusCode: 504, title: "OpenStreetMap took too long. Try again in a minute.");
        }
    }
}
