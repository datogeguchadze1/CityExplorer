using System.Reflection;
using System.Text.Json;
using Lantern.Api.Data;
using Lantern.Api.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace Lantern.Api.Services;

public sealed record SeedPlace(
    string Key, string? OsmId, string Category, double Lat, double Lng, int Radius,
    string TitleEn, string TitleKa, string DescriptionEn, string DescriptionKa, string HintEn, string HintKa,
    List<string>? ExtraOsmIds = null);

public sealed record SeedTour(
    string Slug, int Minutes, string TitleEn, string TitleKa, string DescriptionEn, string DescriptionKa, List<string> Stops);

public sealed record SeedFile(List<SeedPlace> Places, List<SeedTour> Tours);

public sealed record SeedResult(int PlacesAdded, int PlacesUpdated, int PlacesSkippedEdited, int ImportedDuplicatesHidden, int ToursSaved);

/// <summary>
/// Loads the hand-written places and tours (<c>Data/Seed/tbilisi.json</c>, embedded in the app). Safe to run any number of times:
/// places are matched by their <c>key</c>, places an admin edited are left alone, and the matching OpenStreetMap copy of
/// each place is switched off so a quest never offers the same spot twice.
/// </summary>
public sealed class ContentSeeder(LanternDbContext db)
{
    private const string Resource = "Lantern.Api.Data.Seed.tbilisi.json";

    public static SeedFile Load()
    {
        var assembly = Assembly.GetExecutingAssembly();
        using var stream = assembly.GetManifestResourceStream(Resource)
                           ?? throw new InvalidOperationException($"Embedded content {Resource} is missing.");
        return JsonSerializer.Deserialize<SeedFile>(stream, new JsonSerializerOptions(JsonSerializerDefaults.Web))
               ?? throw new InvalidOperationException("The curated content file is empty.");
    }

    public async Task<SeedResult> ApplyAsync(CancellationToken ct = default)
    {
        var seed = Load();
        int added = 0, updated = 0, skipped = 0, hidden = 0;

        var existing = await db.Places.Where(p => p.SeedKey != null).ToDictionaryAsync(p => p.SeedKey!, ct);
        var byKey = new Dictionary<string, Place>();

        foreach (var s in seed.Places)
        {
            if (existing.TryGetValue(s.Key, out var place))
            {
                if (place.EditedByAdmin) { skipped++; byKey[s.Key] = place; continue; }
                Apply(place, s);
                updated++;
            }
            else
            {
                place = new Place { Source = PlaceSource.Curated, SeedKey = s.Key };
                Apply(place, s);
                db.Places.Add(place);
                added++;
            }
            byKey[s.Key] = place;

            // Hide the imported copy of the same place (and never let the import wake it up again).
            foreach (var osmId in new[] { s.OsmId }.Concat(s.ExtraOsmIds ?? []).Where(id => !string.IsNullOrEmpty(id)))
            {
                var copy = await db.Places.FirstOrDefaultAsync(p => p.Source == PlaceSource.Osm && p.OsmId == osmId, ct);
                if (copy is not null && (copy.IsActive || !copy.EditedByAdmin))
                {
                    copy.IsActive = false;
                    copy.EditedByAdmin = true;
                    hidden++;
                }
            }
        }
        await db.SaveChangesAsync(ct);

        var tours = await db.Tours.Include(t => t.Stops).ToDictionaryAsync(t => t.Slug, ct);
        var order = 0;
        foreach (var t in seed.Tours)
        {
            order++;
            if (!tours.TryGetValue(t.Slug, out var tour))
            {
                tour = new Tour { Slug = t.Slug };
                db.Tours.Add(tour);
            }
            tour.TitleEn = t.TitleEn;
            tour.TitleKa = t.TitleKa;
            tour.DescriptionEn = t.DescriptionEn;
            tour.DescriptionKa = t.DescriptionKa;
            tour.EstimatedMinutes = t.Minutes;
            tour.SortOrder = order;
            tour.IsActive = true;

            tour.Stops.Clear();
            var position = 0;
            foreach (var key in t.Stops)
            {
                if (!byKey.TryGetValue(key, out var stopPlace))
                    throw new InvalidOperationException($"Tour '{t.Slug}' uses an unknown place '{key}'.");
                tour.Stops.Add(new TourStop { PlaceId = stopPlace.Id, Position = ++position });
            }
        }
        await db.SaveChangesAsync(ct);
        return new SeedResult(added, updated, skipped, hidden, seed.Tours.Count);
    }

    private static void Apply(Place place, SeedPlace s)
    {
        place.CityId = "tbilisi";
        place.Category = s.Category;
        place.Lat = s.Lat;
        place.Lng = s.Lng;
        place.RadiusMeters = s.Radius;
        place.TitleEn = s.TitleEn;
        place.TitleKa = s.TitleKa;
        place.DescriptionEn = s.DescriptionEn;
        place.DescriptionKa = s.DescriptionKa;
        place.HintEn = s.HintEn;
        place.HintKa = s.HintKa;
        place.IsActive = true;
        place.UpdatedAt = DateTime.UtcNow;
    }
}
