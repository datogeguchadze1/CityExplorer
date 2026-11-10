using System.Net;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using Lantern.Api.Data.Entities;
using Lantern.Api.Domain;
using Lantern.Api.Dtos;
using Lantern.Api.Endpoints;
using Lantern.Api.Services;
using Microsoft.EntityFrameworkCore;

namespace Lantern.Api.Tests;

/// <summary>Guards the hand-written content file: a typo here would send players to the wrong place or show a blank card.</summary>
public class ContentFileTests
{
    private static readonly SeedFile Seed = ContentSeeder.Load();
    private static readonly Regex Georgian = new(@"[ა-ჿ]");

    [Fact]
    public void The_file_has_a_useful_amount_of_content()
    {
        Assert.InRange(Seed.Places.Count, 30, 60);
        Assert.InRange(Seed.Tours.Count, 4, 12);
    }

    [Fact]
    public void Place_keys_are_unique_and_web_safe()
    {
        Assert.Equal(Seed.Places.Count, Seed.Places.Select(p => p.Key).Distinct().Count());
        Assert.All(Seed.Places, p => Assert.Matches("^[a-z0-9-]{3,64}$", p.Key));
    }

    [Fact]
    public void Every_place_has_text_in_both_languages_within_the_database_limits()
    {
        foreach (var p in Seed.Places)
        {
            Assert.False(string.IsNullOrWhiteSpace(p.TitleEn) || string.IsNullOrWhiteSpace(p.DescriptionEn) || string.IsNullOrWhiteSpace(p.HintEn), p.Key);
            Assert.False(string.IsNullOrWhiteSpace(p.TitleKa) || string.IsNullOrWhiteSpace(p.DescriptionKa) || string.IsNullOrWhiteSpace(p.HintKa), p.Key);
            Assert.True(p.TitleEn.Length <= 200 && p.TitleKa.Length <= 200, p.Key + " title length");
            Assert.True(p.DescriptionEn.Length <= 1000 && p.DescriptionKa.Length <= 1000, p.Key + " description length");
            Assert.True(p.HintEn.Length <= 400 && p.HintKa.Length <= 400, p.Key + " hint length");
            // The English fields are English and the Georgian fields are Georgian (a swapped or pasted-twice field shows up here).
            Assert.DoesNotMatch(Georgian, p.TitleEn + p.DescriptionEn + p.HintEn);
            Assert.Matches(Georgian, p.TitleKa);
            Assert.Matches(Georgian, p.DescriptionKa);
            Assert.Matches(Georgian, p.HintKa);
        }
    }

    [Fact]
    public void Every_place_is_inside_Tbilisi_with_a_sensible_radius_and_a_known_category()
    {
        var city = Cities.Get("tbilisi");
        foreach (var p in Seed.Places)
        {
            Assert.InRange(p.Lat, city.South, city.North);
            Assert.InRange(p.Lng, city.West, city.East);
            Assert.InRange(p.Radius, 50, 300);
            Assert.Contains(p.Category, AdminEndpoints.Categories);
        }
    }

    [Fact]
    public void No_two_places_are_the_same_spot()
    {
        foreach (var a in Seed.Places)
            foreach (var b in Seed.Places.Where(b => string.CompareOrdinal(a.Key, b.Key) < 0))
                Assert.True(Geo.DistanceMeters(a.Lat, a.Lng, b.Lat, b.Lng) > 25, $"{a.Key} and {b.Key} are on top of each other");
    }

    [Fact]
    public void Tours_only_use_known_places_without_repeating_one_and_have_real_text()
    {
        var keys = Seed.Places.Select(p => p.Key).ToHashSet();
        Assert.Equal(Seed.Tours.Count, Seed.Tours.Select(t => t.Slug).Distinct().Count());
        foreach (var t in Seed.Tours)
        {
            Assert.Matches("^[a-z0-9-]{3,64}$", t.Slug);
            Assert.InRange(t.Stops.Count, 3, 15);
            Assert.All(t.Stops, k => Assert.Contains(k, keys));
            Assert.Equal(t.Stops.Count, t.Stops.Distinct().Count());
            Assert.InRange(t.Minutes, 30, 480);
            Assert.False(string.IsNullOrWhiteSpace(t.TitleEn) || string.IsNullOrWhiteSpace(t.DescriptionEn), t.Slug);
            Assert.Matches(Georgian, t.TitleKa + t.DescriptionKa);
            Assert.DoesNotMatch(Georgian, t.TitleEn + t.DescriptionEn);
        }
    }

    [Fact]
    public void Every_place_belongs_to_at_least_one_tour()
    {
        var used = Seed.Tours.SelectMany(t => t.Stops).ToHashSet();

        Assert.Empty(Seed.Places.Select(p => p.Key).Where(k => !used.Contains(k)));
    }

    [Fact]
    public void The_stops_of_a_walking_tour_are_close_enough_to_walk()
    {
        // "Beyond the center" is the one tour that is meant to need a metro ride or a taxi.
        foreach (var t in Seed.Tours.Where(t => t.Slug != "beyond-the-center"))
        {
            var places = t.Stops.Select(k => Seed.Places.Single(p => p.Key == k)).ToList();
            for (var i = 1; i < places.Count; i++)
                Assert.True(Geo.DistanceMeters(places[i - 1].Lat, places[i - 1].Lng, places[i].Lat, places[i].Lng) < 4_500,
                    $"{t.Slug}: {places[i - 1].Key} to {places[i].Key} is too far for a walk");
        }
    }
}

public class ContentFactory : AdminFactory;

public class ContentSeedTests(ContentFactory factory) : IClassFixture<ContentFactory>
{
    private async Task<HttpClient> AdminAsync()
    {
        var client = factory.NewClient();
        var response = await client.PostAsJsonAsync("/api/auth/register", new { email = "Admin@Lantern.Test", password = "secret1" });
        if (response.StatusCode == HttpStatusCode.Conflict)
            response = await client.PostAsJsonAsync("/api/auth/login", new { email = "Admin@Lantern.Test", password = "secret1" });
        response.EnsureSuccessStatusCode();
        return factory.NewClient((await response.Content.ReadFromJsonAsync<AuthBody>())!.Token);
    }

    private async Task<SeedResult> SeedAsync()
    {
        var response = await (await AdminAsync()).PostAsync("/api/admin/content/tbilisi", null);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<SeedResult>())!;
    }

    private static readonly SeedFile Seed = ContentSeeder.Load();

    [Fact]
    public async Task Only_admins_can_load_the_content()
    {
        var player = await factory.RegisterAsync();

        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.NewClient().PostAsync("/api/admin/content/tbilisi", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await player.Client.PostAsync("/api/admin/content/tbilisi", null)).StatusCode);
    }

    [Fact]
    public async Task Loading_creates_the_places_and_tours_and_loading_again_changes_nothing()
    {
        var first = await SeedAsync();
        var second = await SeedAsync();

        Assert.True(first.PlacesAdded + first.PlacesUpdated >= Seed.Places.Count);
        Assert.Equal(Seed.Tours.Count, first.ToursSaved);
        Assert.Equal(0, second.PlacesAdded);
        Assert.Equal(Seed.Places.Count, second.PlacesUpdated);
        var counts = await factory.WithDbAsync(async db => (
            Places: await db.Places.CountAsync(p => p.SeedKey != null),
            Tours: await db.Tours.CountAsync(),
            Stops: await db.TourStops.CountAsync()));
        Assert.Equal(Seed.Places.Count, counts.Places);
        Assert.Equal(Seed.Tours.Count, counts.Tours);
        Assert.Equal(Seed.Tours.Sum(t => t.Stops.Count), counts.Stops);
    }

    [Fact]
    public async Task The_imported_copy_of_a_curated_place_is_switched_off_for_good()
    {
        var osmId = Seed.Places.First(p => p.Key == "narikala").OsmId!;
        await factory.WithDbAsync(async db =>
        {
            if (!await db.Places.AnyAsync(p => p.OsmId == osmId))
            {
                db.Places.Add(new Place { Source = PlaceSource.Osm, OsmId = osmId, TitleEn = "Narikala", TitleKa = "ნარიყალა", Lat = 41.6877, Lng = 44.8087, IsActive = true });
                await db.SaveChangesAsync();
            }
        });

        var result = await SeedAsync();

        var copy = await factory.WithDbAsync(db => db.Places.SingleAsync(p => p.OsmId == osmId));
        Assert.False(copy.IsActive);
        Assert.True(copy.EditedByAdmin); // the import leaves it alone from now on
        Assert.True(result.ImportedDuplicatesHidden >= 0);
        var curated = await factory.WithDbAsync(db => db.Places.SingleAsync(p => p.SeedKey == "narikala"));
        Assert.Equal(PlaceSource.Curated, curated.Source);
        Assert.True(curated.IsActive);
        Assert.Null(curated.OsmId);
    }

    [Fact]
    public async Task A_place_an_admin_edited_is_not_overwritten_by_a_reload()
    {
        await SeedAsync();
        await factory.WithDbAsync(async db =>
        {
            var place = await db.Places.SingleAsync(p => p.SeedKey == "rike-park");
            place.TitleEn = "My own name";
            place.EditedByAdmin = true;
            await db.SaveChangesAsync();
        });

        var result = await SeedAsync();

        Assert.True(result.PlacesSkippedEdited >= 1);
        Assert.Equal("My own name", (await factory.WithDbAsync(db => db.Places.SingleAsync(p => p.SeedKey == "rike-park"))).TitleEn);
    }

    [Fact]
    public async Task A_reload_restores_changed_text_on_places_nobody_edited()
    {
        await SeedAsync();
        await factory.WithDbAsync(async db =>
        {
            var place = await db.Places.SingleAsync(p => p.SeedKey == "vera-park");
            place.HintEn = "tampered";
            await db.SaveChangesAsync();
        });

        await SeedAsync();

        var expected = Seed.Places.Single(p => p.Key == "vera-park").HintEn;
        Assert.Equal(expected, (await factory.WithDbAsync(db => db.Places.SingleAsync(p => p.SeedKey == "vera-park"))).HintEn);
    }

    // ---------- the public tours ----------

    [Fact]
    public async Task Anyone_can_list_the_tours_in_order_with_their_stop_counts()
    {
        await SeedAsync();

        var tours = (await factory.NewClient().GetFromJsonAsync<List<TourSummaryDto>>("/api/tours"))!;

        Assert.Equal(Seed.Tours.Select(t => t.Slug), tours.Select(t => t.Slug));
        Assert.Equal(Seed.Tours.Select(t => t.Stops.Count), tours.Select(t => t.StopCount));
        Assert.All(tours, t => Assert.Equal(0, t.VisitedCount)); // a visitor has been nowhere
        Assert.Equal(Seed.Tours[0].TitleKa, tours[0].Title.Ka);
    }

    [Fact]
    public async Task A_tour_lists_its_places_in_walking_order_with_everything_the_app_needs()
    {
        await SeedAsync();
        var first = Seed.Tours.First();

        var tour = (await factory.NewClient().GetFromJsonAsync<TourDto>($"/api/tours/{first.Slug}"))!;

        Assert.Equal(first.Stops, tour.Stops.Select(s => Seed.Places.Single(p => p.TitleEn == s.Place.Title.En).Key));
        Assert.Equal(Enumerable.Range(1, first.Stops.Count), tour.Stops.Select(s => s.Position));
        Assert.All(tour.Stops, s =>
        {
            Assert.Equal("curated", s.Place.Source);
            Assert.NotEmpty(s.Place.Hint.En);
            Assert.False(s.Visited);
        });
    }

    [Fact]
    public async Task An_unknown_tour_is_a_404()
    {
        Assert.Equal(HttpStatusCode.NotFound, (await factory.NewClient().GetAsync("/api/tours/nope")).StatusCode);
    }

    [Fact]
    public async Task A_switched_off_place_disappears_from_its_tour()
    {
        await SeedAsync();
        var tour = Seed.Tours.First();
        var hiddenKey = tour.Stops[1];
        await factory.WithDbAsync(async db =>
        {
            var place = await db.Places.SingleAsync(p => p.SeedKey == hiddenKey);
            place.IsActive = false;
            await db.SaveChangesAsync();
        });

        var shown = (await factory.NewClient().GetFromJsonAsync<TourDto>($"/api/tours/{tour.Slug}"))!;

        Assert.Equal(tour.Stops.Count - 1, shown.Stops.Count);
        Assert.DoesNotContain(shown.Stops, s => s.Place.Title.En == Seed.Places.Single(p => p.Key == hiddenKey).TitleEn);
        await SeedAsync(); // put it back for the other tests
    }

    [Fact]
    public async Task Places_the_player_already_photographed_are_marked_visited()
    {
        await SeedAsync();
        var tour = Seed.Tours.First();
        var player = await factory.RegisterAsync();
        var userId = (await player.Client.GetMeAsync()).Id;
        var placeId = await factory.WithDbAsync(db => db.Places.Where(p => p.SeedKey == tour.Stops[0]).Select(p => p.Id).SingleAsync());
        await factory.WithDbAsync(async db =>
        {
            var quest = new DailyQuest { UserId = userId, PlaceId = placeId, LocalDate = new DateOnly(2026, 11, 1), Difficulty = QuestDifficulty.Easy, Points = 1, Status = QuestStatus.Completed };
            db.DailyQuests.Add(quest);
            db.Submissions.Add(new Submission { UserId = userId, DailyQuestId = quest.Id, Status = SubmissionStatus.Approved });
            // A rejected attempt somewhere else must not count.
            var otherPlace = await db.Places.Where(p => p.SeedKey == tour.Stops[1]).Select(p => p.Id).SingleAsync();
            var other = new DailyQuest { UserId = userId, PlaceId = otherPlace, LocalDate = new DateOnly(2026, 11, 2), Difficulty = QuestDifficulty.Easy, Points = 1, Status = QuestStatus.Open };
            db.DailyQuests.Add(other);
            db.Submissions.Add(new Submission { UserId = userId, DailyQuestId = other.Id, Status = SubmissionStatus.Rejected });
            await db.SaveChangesAsync();
        });

        var detail = (await player.Client.GetFromJsonAsync<TourDto>($"/api/tours/{tour.Slug}"))!;
        var summary = (await player.Client.GetFromJsonAsync<List<TourSummaryDto>>("/api/tours"))!.Single(t => t.Slug == tour.Slug);
        var stranger = (await factory.NewClient().GetFromJsonAsync<TourDto>($"/api/tours/{tour.Slug}"))!;

        Assert.Equal([true, false], detail.Stops.Take(2).Select(s => s.Visited));
        Assert.Equal(1, summary.VisitedCount);
        Assert.DoesNotContain(stranger.Stops, s => s.Visited);
    }
}
