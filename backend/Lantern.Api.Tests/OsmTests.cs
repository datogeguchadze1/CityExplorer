using Lantern.Api.Data.Entities;
using Lantern.Api.Domain;
using Lantern.Api.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Lantern.Api.Tests;

public class OsmParserTests
{
    /// <summary>A trimmed-down Overpass response with the cases the parser must handle.</summary>
    public const string SampleJson = """
        { "elements": [
          { "type": "node", "id": 1, "lat": 41.6941, "lon": 44.8337,
            "tags": { "name": "Narikala", "name:en": "Narikala Fortress", "name:ka": "ნარიყალა", "historic": "castle" } },
          { "type": "way", "id": 2, "center": { "lat": 41.7007, "lon": 44.7968 },
            "tags": { "name": "Vake Park", "leisure": "park" } },
          { "type": "node", "id": 3, "lat": 41.70, "lon": 44.80, "tags": { "tourism": "viewpoint" } },
          { "type": "node", "id": 4, "lat": 41.6941, "lon": 44.8337, "tags": { "name": "Narikala", "historic": "ruins" } },
          { "type": "node", "id": 5, "lat": 41.69, "lon": 44.82, "tags": { "name": "Bridge of Peace", "tourism": "attraction" } },
          { "type": "relation", "id": 6, "tags": { "name": "No Position", "tourism": "attraction" } }
        ] }
        """;

    [Fact]
    public void Keeps_named_places_with_a_position_and_drops_the_rest()
    {
        var places = OsmParser.Parse(SampleJson);

        Assert.Equal(["node/1", "way/2", "node/5"], places.Select(p => p.OsmId).ToArray());
    }

    [Fact]
    public void Reads_names_in_both_languages_and_uses_the_centre_of_outlines()
    {
        var places = OsmParser.Parse(SampleJson);

        var narikala = places[0];
        Assert.Equal("Narikala Fortress", narikala.NameEn);
        Assert.Equal("ნარიყალა", narikala.NameKa);

        var park = places[1];
        Assert.Equal(41.7007, park.Lat);
        Assert.Equal(44.7968, park.Lng);
        Assert.Null(park.NameEn);
    }

    [Fact]
    public void Sets_a_category_and_a_bigger_radius_for_outlines()
    {
        var places = OsmParser.Parse(SampleJson);

        Assert.Equal(["history", "nature", "landmark"], places.Select(p => p.Category).ToArray());
        Assert.Equal([100, 200, 100], places.Select(p => p.RadiusMeters).ToArray());
    }

    [Fact]
    public void Merges_the_same_monument_mapped_twice()
    {
        // ids 1 and 4 share a name and the same ~100 m cell: only the first is kept
        var places = OsmParser.Parse(SampleJson);

        Assert.Single(places, p => p.Name == "Narikala");
    }

    [Theory]
    [InlineData("viewpoint", null, null, null, "viewpoint")]
    [InlineData("artwork", null, null, null, "art")]
    [InlineData("museum", null, null, null, "culture")]
    [InlineData("gallery", null, null, null, "culture")]
    [InlineData(null, "monument", null, null, "history")]
    [InlineData(null, null, "park", null, "nature")]
    [InlineData(null, null, "garden", null, "nature")]
    [InlineData(null, null, null, "fountain", "landmark")]
    [InlineData(null, null, null, "place_of_worship", "architecture")]
    [InlineData("attraction", null, null, null, "landmark")]
    [InlineData(null, null, null, null, "other")]
    public void Maps_openstreetmap_tags_to_a_category(string? tourism, string? historic, string? leisure, string? amenity, string expected)
    {
        Assert.Equal(expected, OsmParser.CategoryOf(tourism, historic, leisure, amenity));
    }

    [Theory]
    [InlineData("""{ "elements": [], "remark": "runtime error: Query timed out in \"query\" at line 3" }""", true)]
    [InlineData("""{ "elements": [], "remark": "Query ran out of memory error" }""", true)]
    [InlineData("""{ "elements": [] }""", false)]
    [InlineData("""{ "elements": [], "remark": "note: this is just a remark" }""", false)]
    public void Detects_a_query_that_failed_on_the_server(string json, bool failed)
    {
        Assert.Equal(failed, OsmParser.HasRuntimeError(json));
    }

    [Fact]
    public void Plain_text_error_pages_are_not_json_and_are_rejected_by_the_parser()
    {
        Assert.ThrowsAny<System.Text.Json.JsonException>(() => OsmParser.Parse("# 502 Gateway Timeout - at capacity"));
    }

    [Fact]
    public void Garbage_responses_give_no_places_and_do_not_crash()
    {
        Assert.Empty(OsmParser.Parse("""{ "elements": [] }"""));
        Assert.Empty(OsmParser.Parse("""{ "remark": "runtime error: Query timed out" }"""));
    }

    [Fact]
    public void The_overpass_query_uses_the_city_box_with_invariant_numbers()
    {
        var query = OsmImporter.BuildQuery(Cities.Get("tbilisi"));

        Assert.Contains("""["name"](41.62,44.68,41.8,44.95);""", query);
        Assert.Contains("out center tags 800;", query);
    }

    [Fact]
    public void The_query_leaves_out_small_memorial_plaques_but_keeps_statues_and_monuments()
    {
        var query = OsmImporter.BuildQuery(Cities.Get("tbilisi"));

        // A bare ["historic"] filter would pull in hundreds of plaques for individual people.
        Assert.DoesNotContain("""nwr["historic"]["name"]""", query);
        Assert.Contains("""["historic"="memorial"]["memorial"~"^(statue|bust|sculpture|monument|stele|war_memorial)$"]""", query);
        Assert.Contains("""["historic"~"^(castle|fort|monument""", query);
        Assert.Contains("""["amenity"="place_of_worship"]["name"]["wikidata"]""", query); // only notable places of worship
    }

    [Fact]
    public void Generated_text_mentions_the_place_in_both_languages()
    {
        var text = PlaceText.For("viewpoint", "Mtatsminda", "მთაწმინდა");

        Assert.Contains("Mtatsminda", text.DescEn);
        Assert.Contains("მთაწმინდა", text.DescKa);
        Assert.False(string.IsNullOrWhiteSpace(text.HintEn));
        Assert.False(string.IsNullOrWhiteSpace(text.HintKa));
    }
}

public class OsmImportTests(LanternFactory factory) : IClassFixture<LanternFactory>
{
    private async Task<OsmImportResult> ImportAsync(string city, IReadOnlyList<OsmPlace> places)
    {
        using var scope = factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<OsmImporter>().UpsertAsync(city, places);
    }

    private static OsmPlace Osm(string id, string name, double lat, double lng) =>
        new(id, lat, lng, name, null, null, "landmark", 100);

    [Fact]
    public async Task Imports_places_once_and_never_duplicates()
    {
        var places = new[] { Osm("node/9001", "Alpha", 41.1, 44.1), Osm("node/9002", "Beta", 41.2, 44.2) };

        var first = await ImportAsync("tbilisi", places);
        var second = await ImportAsync("tbilisi", places);

        Assert.Equal(new OsmImportResult(2, 2, 0), first);
        Assert.Equal(new OsmImportResult(2, 0, 0), second);
        var stored = await factory.WithDbAsync(db => db.Places.CountAsync(p => p.OsmId == "node/9001" || p.OsmId == "node/9002"));
        Assert.Equal(2, stored);
    }

    [Fact]
    public async Task Imported_places_get_default_text_in_both_languages()
    {
        await ImportAsync("tbilisi", [Osm("node/9010", "Gamma Tower", 41.5, 41.5)]);

        var place = await factory.WithDbAsync(db => db.Places.SingleAsync(p => p.OsmId == "node/9010"));

        Assert.Equal(PlaceSource.Osm, place.Source);
        Assert.Contains("Gamma Tower", place.DescriptionEn);
        Assert.Contains("Gamma Tower", place.DescriptionKa);
        Assert.NotEmpty(place.HintEn);
        Assert.True(place.IsActive);
    }

    [Fact]
    public async Task A_reimport_refreshes_changed_names_and_positions()
    {
        await ImportAsync("tbilisi", [Osm("node/9020", "Old Name", 41.3, 44.3)]);

        var result = await ImportAsync("tbilisi", [Osm("node/9020", "New Name", 41.3001, 44.3)]);

        Assert.Equal(1, result.Updated);
        var place = await factory.WithDbAsync(db => db.Places.SingleAsync(p => p.OsmId == "node/9020"));
        Assert.Equal("New Name", place.TitleEn);
        Assert.Equal(41.3001, place.Lat);
    }

    [Fact]
    public async Task A_reimport_never_overwrites_a_place_an_admin_edited()
    {
        await ImportAsync("tbilisi", [Osm("node/9030", "Imported Name", 41.4, 44.4)]);
        await factory.WithDbAsync(async db =>
        {
            var place = await db.Places.SingleAsync(p => p.OsmId == "node/9030");
            place.TitleEn = "Hand-corrected Name";
            place.EditedByAdmin = true;
            await db.SaveChangesAsync();
        });

        var result = await ImportAsync("tbilisi", [Osm("node/9030", "Imported Name v2", 41.4, 44.4)]);

        Assert.Equal(0, result.Updated);
        var place = await factory.WithDbAsync(db => db.Places.SingleAsync(p => p.OsmId == "node/9030"));
        Assert.Equal("Hand-corrected Name", place.TitleEn);
    }

    [Fact]
    public async Task Curated_places_are_never_touched_by_an_import()
    {
        await factory.WithDbAsync(async db =>
        {
            db.Places.Add(new Place { Source = PlaceSource.Curated, TitleEn = "Hand-made", TitleKa = "ხელნაკეთი", Lat = 41.45, Lng = 44.45 });
            await db.SaveChangesAsync();
        });

        await ImportAsync("tbilisi", [Osm("node/9040", "Hand-made", 41.45, 44.45)]);

        var sameTitle = await factory.WithDbAsync(db => db.Places.Where(p => p.TitleEn == "Hand-made").OrderBy(p => p.Source).ToListAsync());
        Assert.Equal([PlaceSource.Curated, PlaceSource.Osm], sameTitle.Select(p => p.Source).ToArray());
        Assert.Null(sameTitle[0].OsmId);
    }
}
