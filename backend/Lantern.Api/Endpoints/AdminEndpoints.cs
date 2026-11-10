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
        group.MapGet("/invites", ListInvites);
        group.MapPost("/invites", CreateInvites);
        group.MapDelete("/invites/{id:guid}", DeactivateInvite);
    }

    private static InviteDto ToDto(InviteCode c) =>
        new(c.Id, c.Code, c.MaxUses, c.UsedCount, c.Note, c.CreatedAt, c.ExpiresAt, c.IsActive);

    private static async Task<IResult> ListInvites(LanternDbContext db, CancellationToken ct)
    {
        var items = await db.InviteCodes.AsNoTracking().OrderByDescending(c => c.CreatedAt).Take(500).ToListAsync(ct);
        return Results.Ok(items.Select(ToDto).ToList());
    }

    private static async Task<IResult> CreateInvites(CreateInvitesRequest request, InviteService invites, CancellationToken ct)
    {
        if (request.Count is < 1 or > 50) return Results.Problem(statusCode: 400, title: "Create between 1 and 50 codes at a time.");
        if (request.MaxUses is < 1 or > 1000) return Results.Problem(statusCode: 400, title: "A code can be used 1 to 1000 times.");
        if (request.ExpiresInDays is < 1 or > 365) return Results.Problem(statusCode: 400, title: "Expiry must be 1 to 365 days.");
        var note = (request.Note ?? "").Trim();
        if (note.Length > 200) return Results.Problem(statusCode: 400, title: "The note is limited to 200 characters.");

        var created = await invites.CreateAsync(request.Count, request.MaxUses, note, request.ExpiresInDays, ct);
        return Results.Ok(created.Select(ToDto).ToList());
    }

    /// <summary>Switches a code off (it stays in the list so the history is not lost).</summary>
    private static async Task<IResult> DeactivateInvite(Guid id, LanternDbContext db, CancellationToken ct)
    {
        var changed = await db.InviteCodes.Where(c => c.Id == id).ExecuteUpdateAsync(s => s.SetProperty(c => c.IsActive, false), ct);
        return changed == 0 ? Results.NotFound() : Results.NoContent();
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
        catch (OsmUnavailableException ex)
        {
            log.LogWarning(ex, "OpenStreetMap import for {City} failed", city);
            return Results.Problem(
                statusCode: 502,
                title: "OpenStreetMap did not answer. These free servers are often busy: try again in a minute.",
                detail: ex.Message);
        }
    }
}
