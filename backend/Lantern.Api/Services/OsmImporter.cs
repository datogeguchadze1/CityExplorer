using System.Globalization;
using System.Text.Json;
using Lantern.Api.Data;
using Lantern.Api.Data.Entities;
using Lantern.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace Lantern.Api.Services;

public sealed record OsmPlace(
    string OsmId, double Lat, double Lng, string Name, string? NameEn, string? NameKa, string Category, int RadiusMeters);

public sealed record OsmImportResult(int Found, int Added, int Updated);

/// <summary>None of the OpenStreetMap servers gave a usable answer.</summary>
public sealed class OsmUnavailableException(string message, Exception? inner = null) : Exception(message, inner);

/// <summary>Turns an Overpass API response into places. Kept separate from the HTTP call so it can be tested.</summary>
public static class OsmParser
{
    public static List<OsmPlace> Parse(string json)
    {
        using var document = JsonDocument.Parse(json);
        var result = new List<OsmPlace>();
        var seen = new HashSet<string>();
        if (!document.RootElement.TryGetProperty("elements", out var elements)) return result;

        foreach (var element in elements.EnumerateArray())
        {
            var type = element.TryGetProperty("type", out var t) ? t.GetString() : null;
            if (type is null || !element.TryGetProperty("id", out var idElement) || !idElement.TryGetInt64(out var id)) continue;
            if (!element.TryGetProperty("tags", out var tags)) continue;

            string? Tag(string key) => tags.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

            var name = Tag("name") ?? Tag("name:en") ?? Tag("name:ka");
            if (string.IsNullOrWhiteSpace(name)) continue;

            double lat, lng;
            if (element.TryGetProperty("lat", out var la) && element.TryGetProperty("lon", out var lo))
            {
                lat = la.GetDouble();
                lng = lo.GetDouble();
            }
            else if (element.TryGetProperty("center", out var c) && c.TryGetProperty("lat", out var cla) && c.TryGetProperty("lon", out var clo))
            {
                lat = cla.GetDouble();
                lng = clo.GetDouble();
            }
            else continue;
            if (!Geo.IsValid(lat, lng)) continue;

            // The same monument is often mapped twice (a point and an outline): keep one per name and ~100 m cell.
            var key = $"{name.Trim().ToLowerInvariant()}|{Math.Round(lat, 3)}|{Math.Round(lng, 3)}";
            if (!seen.Add(key)) continue;

            result.Add(new OsmPlace(
                $"{type}/{id}", lat, lng, name.Trim(), Tag("name:en")?.Trim(), Tag("name:ka")?.Trim(),
                CategoryOf(Tag("tourism"), Tag("historic"), Tag("leisure"), Tag("amenity")),
                type == "node" ? 100 : 200)); // an outline (a park, a building) is bigger than a point
        }
        return result;
    }

    /// <summary>Overpass can answer "200 OK" with a valid JSON body that only says the query failed (timeout, out of memory).</summary>
    public static bool HasRuntimeError(string json)
    {
        using var document = JsonDocument.Parse(json);
        return document.RootElement.TryGetProperty("remark", out var remark)
               && remark.ValueKind == JsonValueKind.String
               && remark.GetString()!.Contains("error", StringComparison.OrdinalIgnoreCase);
    }

    public static string CategoryOf(string? tourism, string? historic, string? leisure, string? amenity) => (tourism, historic, leisure, amenity) switch
    {
        ("viewpoint", _, _, _) => "viewpoint",
        ("artwork", _, _, _) => "art",
        ("museum" or "gallery", _, _, _) => "culture",
        (_, not null, _, _) => "history",
        (_, _, "park" or "garden", _) => "nature",
        (_, _, _, "fountain") => "landmark",
        (_, _, _, "place_of_worship") => "architecture",
        ("attraction", _, _, _) => "landmark",
        _ => "other",
    };
}

/// <summary>Default description and hint text for a place that has none (imported places).</summary>
public static class PlaceText
{
    public static (string DescEn, string DescKa, string HintEn, string HintKa) For(string category, string titleEn, string titleKa)
    {
        var (hintEn, hintKa) = category switch
        {
            "viewpoint" => ("Take the photo from where you can see the view.", "გადაიღე იქიდან, საიდანაც ხედი ჩანს."),
            "art" => ("Get close enough that the artwork fills the frame.", "მიუახლოვდი ისე, რომ ნამუშევარი კადრს ავსებდეს."),
            "culture" => ("Photograph the entrance or the front of the building.", "გადაიღე შესასვლელი ან შენობის ფასადი."),
            "history" => ("Photograph the monument or its plaque.", "გადაიღე ძეგლი ან მისი წარწერა."),
            "nature" => ("Take the photo among the greenery.", "გადაიღე ფოტო მწვანე გარემოში."),
            "landmark" => ("Look for the sign or the main entrance.", "მოძებნე აბრა ან მთავარი შესასვლელი."),
            _ => ("Find the spot and take a photo of it.", "მოძებნე ადგილი და გადაიღე მისი ფოტო."),
        };
        return (
            $"Find {titleEn} and take a photo of it.",
            $"იპოვე „{titleKa}“ და გადაიღე მისი ფოტო.",
            hintEn,
            hintKa);
    }
}

/// <summary>Imports named places for one city from OpenStreetMap (Overpass API).</summary>
public sealed class OsmImporter(HttpClient http, LanternDbContext db, IConfiguration config)
{
    /// <summary>
    /// Public Overpass servers are often busy, so several are tried in turn. They are free community services:
    /// run the import occasionally (per city), not in a loop.
    /// </summary>
    public static readonly string[] DefaultUrls =
    [
        "https://overpass-api.de/api/interpreter",
        "https://maps.mail.ru/osm/tools/overpass/api/interpreter",
        "https://overpass.kumi.systems/api/interpreter",
        "https://overpass.private.coffee/api/interpreter",
    ];
    public const int MaxPlaces = 800;

    public static string BuildQuery(CityInfo city)
    {
        var bbox = string.Create(CultureInfo.InvariantCulture, $"({city.South},{city.West},{city.North},{city.East})");
        return $"""
            [out:json][timeout:90];
            (
              nwr["tourism"~"^(attraction|viewpoint|artwork|museum|gallery)$"]["name"]{bbox};
              nwr["historic"~"^(castle|fort|monument|ruins|archaeological_site|city_gate|tower|manor|church|monastery|wayside_shrine|aqueduct|bridge|building)$"]["name"]{bbox};
              nwr["historic"="memorial"]["memorial"~"^(statue|bust|sculpture|monument|stele|war_memorial)$"]["name"]{bbox};
              nwr["leisure"~"^(park|garden)$"]["name"]{bbox};
              nwr["amenity"="fountain"]["name"]{bbox};
              nwr["amenity"="place_of_worship"]["name"]["wikidata"]{bbox};
            );
            out center tags {MaxPlaces};
            """;
    }

    public async Task<OsmImportResult> ImportAsync(string cityId, CancellationToken ct = default)
    {
        var city = Cities.Get(cityId);
        var urls = config.GetSection("Osm:OverpassUrls").Get<string[]>() is { Length: > 0 } configured ? configured : DefaultUrls;
        var query = BuildQuery(city);
        var problems = new List<string>();

        foreach (var url in urls)
        {
            try
            {
                using var response = await http.PostAsync(
                    url, new FormUrlEncodedContent(new Dictionary<string, string> { ["data"] = query }), ct);
                var body = await response.Content.ReadAsStringAsync(ct);
                if (!response.IsSuccessStatusCode)
                {
                    problems.Add($"{new Uri(url).Host}: HTTP {(int)response.StatusCode}");
                    continue;
                }

                // Busy servers sometimes send a plain-text error with a 200 status, or JSON that only holds a remark.
                List<OsmPlace> found;
                try
                {
                    if (OsmParser.HasRuntimeError(body))
                    {
                        problems.Add($"{new Uri(url).Host}: the query failed on the server");
                        continue;
                    }
                    found = OsmParser.Parse(body);
                }
                catch (JsonException)
                {
                    problems.Add($"{new Uri(url).Host}: busy (did not send data)");
                    continue;
                }

                return await UpsertAsync(city.Id, found, ct);
            }
            catch (HttpRequestException ex)
            {
                problems.Add($"{new Uri(url).Host}: {ex.Message}");
            }
            catch (TaskCanceledException) when (!ct.IsCancellationRequested)
            {
                problems.Add($"{new Uri(url).Host}: timed out");
            }
        }

        throw new OsmUnavailableException($"No OpenStreetMap server answered ({string.Join("; ", problems)}).");
    }

    public async Task<OsmImportResult> UpsertAsync(string cityId, IReadOnlyList<OsmPlace> found, CancellationToken ct = default)
    {
        var ids = found.Select(f => f.OsmId).ToList();
        var existing = await db.Places
            .Where(p => p.Source == PlaceSource.Osm && p.OsmId != null && ids.Contains(p.OsmId))
            .ToDictionaryAsync(p => p.OsmId!, ct);

        int added = 0, updated = 0;
        foreach (var f in found)
        {
            var titleEn = f.NameEn ?? f.Name;
            var titleKa = f.NameKa ?? f.Name;

            if (existing.TryGetValue(f.OsmId, out var place))
            {
                // Refresh what OpenStreetMap owns; never touch curated places (they have no OsmId) or places an admin edited.
                if (place.EditedByAdmin) continue;
                if (place.TitleEn != titleEn || place.TitleKa != titleKa || place.Lat != f.Lat || place.Lng != f.Lng)
                {
                    place.TitleEn = titleEn;
                    place.TitleKa = titleKa;
                    place.Lat = f.Lat;
                    place.Lng = f.Lng;
                    place.UpdatedAt = DateTime.UtcNow;
                    updated++;
                }
                continue;
            }

            var text = PlaceText.For(f.Category, titleEn, titleKa);
            db.Places.Add(new Place
            {
                CityId = cityId,
                Source = PlaceSource.Osm,
                OsmId = f.OsmId,
                TitleEn = titleEn,
                TitleKa = titleKa,
                DescriptionEn = text.DescEn,
                DescriptionKa = text.DescKa,
                HintEn = text.HintEn,
                HintKa = text.HintKa,
                Category = f.Category,
                Lat = f.Lat,
                Lng = f.Lng,
                RadiusMeters = f.RadiusMeters,
            });
            added++;
        }

        await db.SaveChangesAsync(ct);
        return new OsmImportResult(found.Count, added, updated);
    }
}
