using System.Net;
using System.Net.Http.Json;
using Lantern.Api.Data.Entities;
using Lantern.Api.Domain;
using Lantern.Api.Dtos;
using Microsoft.EntityFrameworkCore;

namespace Lantern.Api.Tests;

/// <summary>
/// Each test works in its own spot on the map (see <see cref="Site"/>), so tests can share one database
/// without seeing each other's places.
/// </summary>
public class QuestTests(LanternFactory factory) : IClassFixture<LanternFactory>
{
    private static readonly DateTimeOffset Morning = DateTimeOffset.Parse("2026-11-10T08:00:00Z");

    /// <summary>A map position far (50+ km) from every other site.</summary>
    private static (double Lat, double Lng) Site(int n) => (40.0 + n * 0.5, 40.0 + n * 0.5);

    private static (double Lat, double Lng) North((double Lat, double Lng) site, double meters) =>
        (site.Lat + meters / 111_320.0, site.Lng);

    private async Task<Place> AddPlaceAsync(
        (double Lat, double Lng) at, string title, PlaceSource source = PlaceSource.Curated, bool active = true)
    {
        var place = new Place
        {
            Source = source,
            OsmId = source == PlaceSource.Osm ? $"node/{Guid.NewGuid():N}"[..20] : null,
            TitleEn = title,
            TitleKa = title,
            Lat = at.Lat,
            Lng = at.Lng,
            IsActive = active,
        };
        await factory.WithDbAsync(async db =>
        {
            db.Places.Add(place);
            await db.SaveChangesAsync();
        });
        return place;
    }

    private static async Task<TodayQuestsResponse> TodayAsync(HttpClient client, (double Lat, double Lng) at)
    {
        var response = await client.GetAsync($"/api/quests/today?lat={at.Lat.ToString(System.Globalization.CultureInfo.InvariantCulture)}&lng={at.Lng.ToString(System.Globalization.CultureInfo.InvariantCulture)}");
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<TodayQuestsResponse>())!;
    }

    // ---------- choosing ----------

    [Fact]
    public async Task Easy_is_near_medium_is_between_and_hard_is_a_real_walk()
    {
        factory.Clock.SetUtcNow(Morning);
        var site = Site(1);
        await AddPlaceAsync(North(site, 300), "Near");
        await AddPlaceAsync(North(site, 1_800), "Middle");
        await AddPlaceAsync(North(site, 4_400), "Far");
        var player = await factory.RegisterAsync();

        var today = await TodayAsync(player.Client, site);

        Assert.Equal("2026-11-10", today.Date);
        Assert.Equal(["easy", "medium", "hard"], today.Quests.Select(q => q.Difficulty).ToArray());
        Assert.Equal([1, 2, 3], today.Quests.Select(q => q.Points).ToArray());
        Assert.Equal(["Near", "Middle", "Far"], today.Quests.Select(q => q.Place.Title.En).ToArray());
        Assert.All(today.Quests, q => Assert.Equal("open", q.Status));
        Assert.InRange(today.Quests[0].DistanceMeters, 250, 350);
        Assert.True(today.Quests[2].DistanceMeters > 4_000);
    }

    [Fact]
    public async Task The_quest_carries_the_whole_place_for_the_map_and_the_photo_check()
    {
        factory.Clock.SetUtcNow(Morning);
        var site = Site(2);
        var place = await AddPlaceAsync(North(site, 400), "Detailed");
        var player = await factory.RegisterAsync();

        var quest = (await TodayAsync(player.Client, site)).Quests.Single();

        Assert.Equal(place.Id, quest.Place.Id);
        Assert.Equal(place.Lat, quest.Place.Lat);
        Assert.Equal(place.Lng, quest.Place.Lng);
        Assert.Equal(100, quest.Place.RadiusMeters);
        Assert.Equal("curated", quest.Place.Source);
        Assert.Equal("Detailed", quest.Place.Title.Ka);
    }

    [Fact]
    public async Task The_same_quests_come_back_all_day_even_from_somewhere_else()
    {
        factory.Clock.SetUtcNow(Morning);
        var site = Site(3);
        await AddPlaceAsync(North(site, 300), "A");
        await AddPlaceAsync(North(site, 1_800), "B");
        await AddPlaceAsync(North(site, 4_400), "C");
        var player = await factory.RegisterAsync();

        var first = await TodayAsync(player.Client, site);
        var again = await TodayAsync(player.Client, Site(40)); // pretend the player walked far away

        Assert.Equal(first.Quests.Select(q => q.Id), again.Quests.Select(q => q.Id));
        Assert.Equal(first.Quests.Select(q => q.Place.Id), again.Quests.Select(q => q.Place.Id));
    }

    [Fact]
    public async Task A_new_day_brings_new_quests_that_avoid_yesterdays_places()
    {
        factory.Clock.SetUtcNow(Morning);
        var site = Site(4);
        foreach (var meters in new[] { 250, 400, 1_700, 2_100, 4_200, 4_600 })
            await AddPlaceAsync(North(site, meters), $"Place {meters}");
        var player = await factory.RegisterAsync();

        var day1 = await TodayAsync(player.Client, site);
        factory.Clock.Advance(TimeSpan.FromDays(1));
        var day2 = await TodayAsync(player.Client, site);

        Assert.Equal("2026-11-11", day2.Date);
        Assert.Equal(3, day2.Quests.Count);
        Assert.Empty(day1.Quests.Select(q => q.Place.Id).Intersect(day2.Quests.Select(q => q.Place.Id)));
        Assert.Empty(day1.Quests.Select(q => q.Id).Intersect(day2.Quests.Select(q => q.Id)));
    }

    [Fact]
    public async Task The_day_rolls_over_at_midnight_in_Georgia()
    {
        factory.Clock.SetUtcNow(DateTimeOffset.Parse("2026-11-10T19:59:50Z")); // 23:59:50 in Georgia
        var site = Site(5);
        foreach (var meters in new[] { 250, 400, 1_700, 2_100, 4_200, 4_600 })
            await AddPlaceAsync(North(site, meters), $"Place {meters}");
        var player = await factory.RegisterAsync();

        var before = await TodayAsync(player.Client, site);
        factory.Clock.Advance(TimeSpan.FromSeconds(20)); // now 00:00:10 on the 11th
        var after = await TodayAsync(player.Client, site);

        Assert.Equal("2026-11-10", before.Date);
        Assert.Equal("2026-11-11", after.Date);
        Assert.Empty(before.Quests.Select(q => q.Id).Intersect(after.Quests.Select(q => q.Id)));
    }

    // ---------- not enough places ----------

    [Fact]
    public async Task No_places_nearby_means_no_quests_instead_of_an_error()
    {
        factory.Clock.SetUtcNow(Morning);
        var player = await factory.RegisterAsync();

        var today = await TodayAsync(player.Client, Site(6));

        Assert.Empty(today.Quests);
        Assert.Equal("2026-11-10", today.Date);
    }

    [Fact]
    public async Task With_too_few_places_the_missing_quest_is_added_later_without_changing_the_others()
    {
        factory.Clock.SetUtcNow(Morning);
        var site = Site(7);
        await AddPlaceAsync(North(site, 300), "One");
        await AddPlaceAsync(North(site, 1_800), "Two");
        var player = await factory.RegisterAsync();

        var partial = await TodayAsync(player.Client, site);
        await AddPlaceAsync(North(site, 4_400), "Three");
        var complete = await TodayAsync(player.Client, site);

        Assert.Equal(["easy", "medium"], partial.Quests.Select(q => q.Difficulty).ToArray());
        Assert.Equal(["easy", "medium", "hard"], complete.Quests.Select(q => q.Difficulty).ToArray());
        Assert.Equal(partial.Quests.Select(q => q.Id), complete.Quests.Take(2).Select(q => q.Id));
        Assert.Equal("Three", complete.Quests[2].Place.Title.En);
    }

    [Fact]
    public async Task Switched_off_places_and_far_away_places_are_never_used()
    {
        factory.Clock.SetUtcNow(Morning);
        var site = Site(8);
        await AddPlaceAsync(North(site, 300), "Switched off", active: false);
        await AddPlaceAsync(North(site, 12_000), "Too far away"); // beyond the 9 km search radius
        await AddPlaceAsync(North(site, 600), "The only valid one");
        var player = await factory.RegisterAsync();

        var today = await TodayAsync(player.Client, site);

        var quest = Assert.Single(today.Quests);
        Assert.Equal("The only valid one", quest.Place.Title.En);
    }

    // ---------- requests ----------

    [Fact]
    public async Task Without_a_position_the_players_city_centre_is_used()
    {
        factory.Clock.SetUtcNow(Morning);
        var batumi = Cities.Get("batumi");
        await AddPlaceAsync(North((batumi.Lat, batumi.Lng), 200), "Batumi spot");
        var player = await factory.RegisterAsync();
        await player.Client.SetProgressAsync(points: 0, city: "batumi");

        var response = await player.Client.GetAsync("/api/quests/today"); // no lat/lng
        var today = (await response.Content.ReadFromJsonAsync<TodayQuestsResponse>())!;

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains(today.Quests, q => q.Place.Title.En == "Batumi spot");
    }

    [Theory]
    [InlineData("lat=95&lng=44")]
    [InlineData("lat=41&lng=181")]
    [InlineData("lat=abc&lng=44")]
    public async Task Invalid_positions_are_rejected(string query)
    {
        var player = await factory.RegisterAsync();

        var response = await player.Client.GetAsync($"/api/quests/today?{query}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Quests_need_an_account()
    {
        var response = await factory.NewClient().GetAsync("/api/quests/today?lat=41&lng=44");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Players_get_their_own_quests()
    {
        factory.Clock.SetUtcNow(Morning);
        var site = Site(9);
        await AddPlaceAsync(North(site, 300), "Shared place");
        var one = await factory.RegisterAsync();
        var two = await factory.RegisterAsync();

        var questOne = (await TodayAsync(one.Client, site)).Quests.Single();
        var questTwo = (await TodayAsync(two.Client, site)).Quests.Single();

        Assert.NotEqual(questOne.Id, questTwo.Id); // same place, separate quests (and separate progress)
        Assert.Equal(questOne.Place.Id, questTwo.Place.Id);
    }

    // ---------- finishing and races ----------

    [Fact]
    public async Task Recording_a_completion_marks_the_quest_completed()
    {
        factory.Clock.SetUtcNow(Morning);
        var site = Site(10);
        await AddPlaceAsync(North(site, 300), "To complete");
        var player = await factory.RegisterAsync();
        var quest = (await TodayAsync(player.Client, site)).Quests.Single();

        var done = await player.Client.PostAsJsonAsync(
            "/api/me/completions", new { items = new[] { new { questId = quest.Id.ToString(), points = 1 } } });

        Assert.Equal(HttpStatusCode.NoContent, done.StatusCode);
        var after = (await TodayAsync(player.Client, site)).Quests.Single();
        Assert.Equal("completed", after.Status);
    }

    [Fact]
    public async Task Nobody_can_complete_someone_elses_quest()
    {
        factory.Clock.SetUtcNow(Morning);
        var site = Site(11);
        await AddPlaceAsync(North(site, 300), "Not yours");
        var owner = await factory.RegisterAsync();
        var thief = await factory.RegisterAsync();
        var quest = (await TodayAsync(owner.Client, site)).Quests.Single();

        await thief.Client.PostAsJsonAsync(
            "/api/me/completions", new { items = new[] { new { questId = quest.Id.ToString(), points = 1 } } });

        Assert.Equal("open", (await TodayAsync(owner.Client, site)).Quests.Single().Status);
    }

    [Fact]
    public async Task Parallel_first_requests_create_exactly_one_set_of_quests()
    {
        factory.Clock.SetUtcNow(Morning);
        var site = Site(12);
        foreach (var meters in new[] { 300, 1_800, 4_400 })
            await AddPlaceAsync(North(site, meters), $"Race {meters}");
        var player = await factory.RegisterAsync();

        var responses = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => TodayAsync(player.Client, site)));

        var ids = responses.Select(r => string.Join(",", r.Quests.Select(q => q.Id))).Distinct().ToList();
        Assert.Single(ids);
        Assert.Equal(3, responses[0].Quests.Count);
        var me = await player.Client.GetMeAsync();
        var rows = await factory.WithDbAsync(db => db.DailyQuests.CountAsync(q => q.UserId == me.Id));
        Assert.Equal(3, rows);
    }
}
