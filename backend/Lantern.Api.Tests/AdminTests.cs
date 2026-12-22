using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Lantern.Api.Data.Entities;
using Lantern.Api.Dtos;
using Lantern.Api.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Lantern.Api.Tests;

/// <summary>The API with an admin email configured and a fake OpenStreetMap server (no internet needed).</summary>
public class AdminFactory : LanternFactory
{
    public const string AdminEmail = "admin@lantern.test";

    /// <summary>What the fake Overpass server answers. Set <see cref="OverpassFails"/> to simulate an outage.</summary>
    public string OverpassJson { get; set; } = OsmParserTests.SampleJson;
    public bool OverpassFails { get; set; }

    // Three fake servers in the order the importer tries them: busy, error remark, then a good one.
    protected override Dictionary<string, string?> ExtraSettings() => new()
    {
        ["Admin:Email"] = AdminEmail,
        ["Osm:OverpassUrls:0"] = "http://busy.test/api",
        ["Osm:OverpassUrls:1"] = "http://remark.test/api",
        ["Osm:OverpassUrls:2"] = "http://ok.test/api",
    };

    protected override void ConfigureMoreServices(IServiceCollection services)
    {
        services.AddHttpClient<OsmImporter>()
            .ConfigurePrimaryHttpMessageHandler(() => new FakeOverpass(this));
    }

    private sealed class FakeOverpass(AdminFactory owner) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            static HttpResponseMessage Ok(string body) => new(HttpStatusCode.OK)
            {
                Content = new StringContent(body, System.Text.Encoding.UTF8, "application/json"),
            };

            switch (request.RequestUri!.Host)
            {
                case "busy.test": // what a real overloaded server does: "200 OK" with a plain-text error
                    return Task.FromResult(Ok("# 502 Gateway Timeout - This Overpass API server is currently at capacity."));
                case "remark.test": // valid JSON that only says the query failed
                    return Task.FromResult(Ok("""{ "elements": [], "remark": "runtime error: Query ran out of memory" }"""));
                default:
                    if (owner.OverpassFails) throw new HttpRequestException("pretend the network is down");
                    return Task.FromResult(Ok(owner.OverpassJson));
            }
        }
    }
}

public class AdminTests(AdminFactory factory) : IClassFixture<AdminFactory>
{
    private static PlaceUpsertRequest ValidPlace(string title = "Test Place") => new(
        "tbilisi", "ტესტი", title, "Find it.", "იპოვე.", "Look up.", "ახედე.", "landmark", 41.7, 44.8, 100, true);

    /// <summary>The configured admin address, registered (or logged in) with different capitals than the configuration.</summary>
    private async Task<TestPlayer> GetAdminAsync()
    {
        const string email = "Admin@Lantern.Test"; // matching ignores case
        var client = factory.NewClient();
        var response = await client.PostAsJsonAsync("/api/auth/register", new { email, password = "secret1" });
        if (response.StatusCode == HttpStatusCode.Conflict)
            response = await client.PostAsJsonAsync("/api/auth/login", new { email, password = "secret1" });
        response.EnsureSuccessStatusCode();
        var token = (await response.Content.ReadFromJsonAsync<AuthBody>())!.Token;
        return new TestPlayer(email, "secret1", token, factory.NewClient(token));
    }

    // ---------- who may use it ----------

    [Fact]
    public async Task Anonymous_visitors_get_401_and_normal_players_get_403()
    {
        var anonymous = factory.NewClient();
        var player = await factory.RegisterAsync();

        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/admin/places")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await player.Client.GetAsync("/api/admin/places")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await player.Client.PostAsJsonAsync("/api/admin/places", ValidPlace())).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await player.Client.PostAsync("/api/admin/places/import-osm?city=tbilisi", null)).StatusCode);
    }

    [Fact]
    public async Task The_configured_email_becomes_admin_ignoring_case_and_others_do_not()
    {
        var admin = await GetAdminAsync();
        var player = await factory.RegisterAsync();

        Assert.True((await admin.Client.GetMeAsync()).IsAdmin);
        Assert.False((await player.Client.GetMeAsync()).IsAdmin);
        Assert.Equal(HttpStatusCode.OK, (await admin.Client.GetAsync("/api/admin/places")).StatusCode);
    }

    // ---------- places ----------

    [Theory]
    [InlineData("old BRIDGE", true)]   // capitals do not matter
    [InlineData("100%", true)]
    [InlineData("Old%Tower", false)]   // % and _ are ordinary characters, not wildcards
    [InlineData("Old_Bridge", false)]
    public async Task Searching_places_ignores_case_and_takes_the_text_literally(string search, bool found)
    {
        var admin = await GetAdminAsync();
        const string title = "Old Bridge 100% Tower";
        (await admin.Client.PostAsJsonAsync("/api/admin/places", ValidPlace(title))).EnsureSuccessStatusCode();

        var result = await admin.Client.GetFromJsonAsync<AdminPlacesResponse>($"/api/admin/places?q={Uri.EscapeDataString(search)}");

        Assert.Equal(found, result!.Items.Any(p => p.TitleEn == title));
    }

    [Fact]
    public async Task An_admin_can_add_edit_find_and_switch_off_a_place()
    {
        var admin = await GetAdminAsync();
        var title = $"Corner Café {Guid.NewGuid():N}"[..20];

        var created = await admin.Client.PostAsJsonAsync("/api/admin/places", ValidPlace(title));
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var place = (await created.Content.ReadFromJsonAsync<AdminPlaceDto>())!;
        Assert.Equal("curated", place.Source);
        Assert.True(place.IsActive);

        var list = (await admin.Client.GetFromJsonAsync<AdminPlacesResponse>($"/api/admin/places?q={Uri.EscapeDataString(title)}"))!;
        Assert.Contains(list.Items, p => p.Id == place.Id);

        var edit = await admin.Client.PutAsJsonAsync($"/api/admin/places/{place.Id}", ValidPlace(title) with { RadiusMeters = 150, Category = "food" });
        Assert.Equal(HttpStatusCode.OK, edit.StatusCode);
        var edited = (await edit.Content.ReadFromJsonAsync<AdminPlaceDto>())!;
        Assert.Equal(150, edited.RadiusMeters);
        Assert.Equal("food", edited.Category);

        Assert.Equal(HttpStatusCode.NoContent, (await admin.Client.DeleteAsync($"/api/admin/places/{place.Id}")).StatusCode);
        var off = (await admin.Client.GetFromJsonAsync<AdminPlacesResponse>($"/api/admin/places?q={Uri.EscapeDataString(title)}&active=false"))!;
        Assert.Contains(off.Items, p => p.Id == place.Id && !p.IsActive);
    }

    [Fact]
    public async Task A_title_in_one_language_is_copied_to_the_other()
    {
        var admin = await GetAdminAsync();

        var response = await admin.Client.PostAsJsonAsync("/api/admin/places",
            ValidPlace() with { TitleKa = "", TitleEn = "Only English" });

        var place = (await response.Content.ReadFromJsonAsync<AdminPlaceDto>())!;
        Assert.Equal("Only English", place.TitleKa);
    }

    [Theory]
    [InlineData("paris", "Title", "landmark", 41.7, 44.8, 100)]   // unknown city
    [InlineData("tbilisi", "", "landmark", 41.7, 44.8, 100)]      // no title
    [InlineData("tbilisi", "Title", "nonsense", 41.7, 44.8, 100)] // unknown category
    [InlineData("tbilisi", "Title", "landmark", 95.0, 44.8, 100)] // impossible latitude
    [InlineData("tbilisi", "Title", "landmark", 41.7, 44.8, 5)]   // radius too small
    [InlineData("tbilisi", "Title", "landmark", 41.7, 44.8, 600)] // radius too big
    public async Task Invalid_places_are_rejected_with_a_reason(string city, string title, string category, double lat, double lng, int radius)
    {
        var admin = await GetAdminAsync();

        var response = await admin.Client.PostAsJsonAsync("/api/admin/places",
            new PlaceUpsertRequest(city, "", title, "", "", "", "", category, lat, lng, radius, true));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.False(string.IsNullOrWhiteSpace((await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("detail").GetString()));
    }

    [Fact]
    public async Task Editing_or_removing_an_unknown_place_is_a_404()
    {
        var admin = await GetAdminAsync();

        Assert.Equal(HttpStatusCode.NotFound, (await admin.Client.PutAsJsonAsync($"/api/admin/places/{Guid.NewGuid()}", ValidPlace())).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.Client.DeleteAsync($"/api/admin/places/{Guid.NewGuid()}")).StatusCode);
    }

    // ---------- OpenStreetMap import ----------

    [Fact]
    public async Task Importing_from_openstreetmap_adds_places_once()
    {
        var admin = await GetAdminAsync();
        factory.OverpassFails = false;
        factory.OverpassJson = OsmParserTests.SampleJson;

        var first = await admin.Client.PostAsync("/api/admin/places/import-osm?city=tbilisi", null);
        var firstBody = (await first.Content.ReadFromJsonAsync<OsmImportResult>())!;
        var second = (await (await admin.Client.PostAsync("/api/admin/places/import-osm?city=tbilisi", null)).Content.ReadFromJsonAsync<OsmImportResult>())!;

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(3, firstBody.Found);
        Assert.Equal(3, firstBody.Added);
        Assert.Equal(0, second.Added);
        var names = await factory.WithDbAsync(db => db.Places.Where(p => p.Source == PlaceSource.Osm).Select(p => p.TitleEn).ToListAsync());
        Assert.Contains("Narikala Fortress", names);
    }

    [Fact]
    public async Task Import_reports_an_unknown_city_and_an_openstreetmap_outage_clearly()
    {
        var admin = await GetAdminAsync();

        Assert.Equal(HttpStatusCode.BadRequest, (await admin.Client.PostAsync("/api/admin/places/import-osm?city=paris", null)).StatusCode);

        factory.OverpassFails = true;
        try
        {
            var down = await admin.Client.PostAsync("/api/admin/places/import-osm?city=tbilisi", null);
            Assert.Equal(HttpStatusCode.BadGateway, down.StatusCode);
            var detail = (await down.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("detail").GetString()!;
            Assert.Contains("busy.test", detail);   // says which servers failed and why
            Assert.Contains("ok.test", detail);
        }
        finally
        {
            factory.OverpassFails = false;
        }
    }

    [Fact]
    public async Task Import_skips_busy_servers_and_uses_the_next_one()
    {
        var admin = await GetAdminAsync();
        factory.OverpassFails = false;
        factory.OverpassJson = """{ "elements": [ { "type": "node", "id": 888001, "lat": 41.56, "lon": 44.56, "tags": { "name": "Found On Third Server", "tourism": "attraction" } } ] }""";

        // busy.test answers with text and remark.test with an error remark; only ok.test (third) has data.
        var response = await admin.Client.PostAsync("/api/admin/places/import-osm?city=tbilisi", null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = (await response.Content.ReadFromJsonAsync<OsmImportResult>())!;
        Assert.Equal(1, result.Found);
        var stored = await factory.WithDbAsync(db => db.Places.AnyAsync(p => p.OsmId == "node/888001"));
        Assert.True(stored);
    }

    [Fact]
    public async Task Editing_an_imported_place_protects_it_from_the_next_import()
    {
        var admin = await GetAdminAsync();
        factory.OverpassFails = false;
        factory.OverpassJson = """{ "elements": [ { "type": "node", "id": 777001, "lat": 41.55, "lon": 44.55, "tags": { "name": "Original Name", "tourism": "attraction" } } ] }""";
        await admin.Client.PostAsync("/api/admin/places/import-osm?city=tbilisi", null);
        var imported = await factory.WithDbAsync(db => db.Places.SingleAsync(p => p.OsmId == "node/777001"));

        var edit = await admin.Client.PutAsJsonAsync($"/api/admin/places/{imported.Id}", ValidPlace("Corrected Name"));
        Assert.Equal(HttpStatusCode.OK, edit.StatusCode);

        factory.OverpassJson = """{ "elements": [ { "type": "node", "id": 777001, "lat": 41.55, "lon": 44.55, "tags": { "name": "Original Name Again", "tourism": "attraction" } } ] }""";
        var again = (await (await admin.Client.PostAsync("/api/admin/places/import-osm?city=tbilisi", null)).Content.ReadFromJsonAsync<OsmImportResult>())!;

        Assert.Equal(0, again.Updated);
        var final = await factory.WithDbAsync(db => db.Places.SingleAsync(p => p.OsmId == "node/777001"));
        Assert.Equal("Corrected Name", final.TitleEn);
        Assert.True(final.EditedByAdmin);
        Assert.Equal(PlaceSource.Osm, final.Source);
    }
}
