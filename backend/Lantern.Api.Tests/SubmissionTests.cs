using System.Collections.Concurrent;
using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using Lantern.Api.Data.Entities;
using Lantern.Api.Dtos;
using Lantern.Api.Services;
using Lantern.Api.Services.Photos;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Lantern.Api.Tests;

/// <summary>A photo check the tests control: counts calls and answers whatever the test says.</summary>
public sealed class FakeVerifier : IPhotoVerifier
{
    public string Name { get; set; } = "fake";
    public int Calls;
    public Func<PhotoCheck, PhotoVerdict> Behavior { get; set; } = _ => new PhotoVerdict(true, 90, "Looks right.", "fake");

    public Task<PhotoVerdict> VerifyAsync(PhotoCheck check, CancellationToken ct = default)
    {
        Interlocked.Increment(ref Calls);
        return Task.FromResult(Behavior(check));
    }
}

public sealed class MemoryPhotoStore : IPhotoStore
{
    public ConcurrentDictionary<string, byte[]> Files { get; } = new();

    public Task<string> SaveAsync(Guid userId, Guid submissionId, string kind, byte[] jpeg, CancellationToken ct = default)
    {
        var key = $"{userId:N}/{submissionId:N}-{kind}.jpg";
        Files[key] = jpeg;
        return Task.FromResult(key);
    }

    public Task<byte[]?> ReadAsync(string key, CancellationToken ct = default) =>
        Task.FromResult(Files.TryGetValue(key, out var bytes) ? bytes : null);

    public Task DeleteAsync(string key, CancellationToken ct = default)
    {
        Files.TryRemove(key, out _);
        return Task.CompletedTask;
    }
}

public class SubmissionFactory : LanternFactory
{
    public FakeVerifier Verifier { get; } = new();
    public MemoryPhotoStore Store { get; } = new();

    protected override void ConfigureMoreServices(IServiceCollection services)
    {
        services.RemoveAll<IPhotoVerifier>();
        services.AddSingleton<IPhotoVerifier>(Verifier);
        services.RemoveAll<IPhotoStore>();
        services.AddSingleton<IPhotoStore>(Store);
    }
}

public class SubmissionTests(SubmissionFactory factory) : IClassFixture<SubmissionFactory>
{
    private static readonly DateTimeOffset Morning = DateTimeOffset.Parse("2026-11-10T08:00:00Z");
    private static int _seed = 1000;
    private static int _site = 100;

    private static int NextSeed() => Interlocked.Increment(ref _seed) * 7;
    private static byte[] NewPhoto() => TestImages.Jpeg(NextSeed());

    /// <summary>A map spot of its own (far from every other test's spot).</summary>
    private static (double Lat, double Lng) NewSite()
    {
        var n = Interlocked.Increment(ref _site);
        return (30.0 + n * 0.3 % 40, -100.0 + n * 0.7 % 80);
    }

    private static (double Lat, double Lng) North((double Lat, double Lng) site, double meters) => (site.Lat + meters / 111_320.0, site.Lng);

    private async Task AddPlaceAsync((double Lat, double Lng) at, string title)
    {
        await factory.WithDbAsync(async db =>
        {
            db.Places.Add(new Place { Source = PlaceSource.Curated, TitleEn = title, TitleKa = title, Lat = at.Lat, Lng = at.Lng, IsActive = true });
            await db.SaveChangesAsync();
        });
    }

    /// <summary>One place 300 m north of a fresh spot, a new player, and their only (easy) quest.</summary>
    private async Task<(TestPlayer Player, QuestDto Quest, (double Lat, double Lng) Spot)> OneQuestAsync()
    {
        factory.Clock.SetUtcNow(Morning);
        var site = NewSite();
        var spot = North(site, 300);
        await AddPlaceAsync(spot, "Spot");
        var player = await factory.RegisterAsync();
        var quest = (await TodayAsync(player, site)).Quests.Single();
        return (player, quest, spot);
    }

    private static async Task<TodayQuestsResponse> TodayAsync(TestPlayer player, (double Lat, double Lng) at)
    {
        var url = string.Create(CultureInfo.InvariantCulture, $"/api/quests/today?lat={at.Lat}&lng={at.Lng}");
        return (await player.Client.GetFromJsonAsync<TodayQuestsResponse>(url))!;
    }

    private static MultipartFormDataContent Form(byte[]? photo, double lat, double lng, double accuracy = 10, byte[]? selfie = null)
    {
        var form = new MultipartFormDataContent();
        if (photo is not null) form.Add(new ByteArrayContent(photo), "photo", "photo.jpg");
        if (selfie is not null) form.Add(new ByteArrayContent(selfie), "selfie", "selfie.jpg");
        form.Add(new StringContent(lat.ToString(CultureInfo.InvariantCulture)), "lat");
        form.Add(new StringContent(lng.ToString(CultureInfo.InvariantCulture)), "lng");
        form.Add(new StringContent(accuracy.ToString(CultureInfo.InvariantCulture)), "accuracy");
        return form;
    }

    private static async Task<SubmissionOutcome> SubmitAsync(
        TestPlayer player, Guid questId, byte[] photo, (double Lat, double Lng) at, double accuracy = 10, byte[]? selfie = null)
    {
        var response = await player.Client.PostAsync($"/api/quests/{questId}/submit", Form(photo, at.Lat, at.Lng, accuracy, selfie));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<SubmissionOutcome>())!;
    }

    private async Task<List<Submission>> RowsAsync(Guid questId) =>
        await factory.WithDbAsync(db => db.Submissions.Where(s => s.DailyQuestId == questId).ToListAsync());

    // ---------- the happy path ----------

    [Fact]
    public async Task A_photo_at_the_spot_earns_points_streak_and_km_on_the_server()
    {
        var (player, quest, spot) = await OneQuestAsync();

        var outcome = await SubmitAsync(player, quest.Id, NewPhoto(), spot);

        Assert.Equal("approved", outcome.Status);
        Assert.Equal(1, outcome.PointsAwarded); // easy = 1
        Assert.Equal(0, outcome.PointsBefore);
        Assert.Equal(1, outcome.PointsTotal);
        Assert.Equal(1, outcome.Streak);

        var me = await player.Client.GetMeAsync();
        Assert.Equal(1, me.Points);
        Assert.Equal(1, me.Streak);
        Assert.Equal(0.3m, me.Km); // the ~300 m walk to the spot
        Assert.Contains(quest.Id.ToString(), me.Completed);

        var row = Assert.Single(await RowsAsync(quest.Id));
        Assert.Equal(SubmissionStatus.Approved, row.Status);
        Assert.Equal("fake", row.VerifiedBy);
        Assert.NotNull(row.PhotoPath);
        Assert.True(factory.Store.Files.ContainsKey(row.PhotoPath!));

        var today = await TodayAsync(player, spot);
        Assert.Equal("completed", today.Quests.Single().Status);
    }

    [Fact]
    public async Task The_selfie_is_stored_too_when_sent()
    {
        var (player, quest, spot) = await OneQuestAsync();

        var outcome = await SubmitAsync(player, quest.Id, NewPhoto(), spot, selfie: NewPhoto());

        Assert.Equal("approved", outcome.Status);
        var row = Assert.Single(await RowsAsync(quest.Id));
        Assert.NotNull(row.SelfiePath);
        Assert.True(factory.Store.Files.ContainsKey(row.SelfiePath!));
    }

    [Fact]
    public async Task A_quest_can_only_be_completed_once()
    {
        var (player, quest, spot) = await OneQuestAsync();
        await SubmitAsync(player, quest.Id, NewPhoto(), spot);

        var again = await SubmitAsync(player, quest.Id, NewPhoto(), spot);

        Assert.Equal("rejected", again.Status);
        Assert.Equal("already_done", again.Reason);
        Assert.Equal(1, (await player.Client.GetMeAsync()).Points);
    }

    [Fact]
    public async Task Two_submissions_at_the_same_moment_award_the_quest_once()
    {
        var (player, quest, spot) = await OneQuestAsync();
        var photoA = NewPhoto();
        var photoB = NewPhoto();

        var results = await Task.WhenAll(
            player.Client.PostAsync($"/api/quests/{quest.Id}/submit", Form(photoA, spot.Lat, spot.Lng)),
            player.Client.PostAsync($"/api/quests/{quest.Id}/submit", Form(photoB, spot.Lat, spot.Lng)));

        Assert.All(results, r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));
        var me = await player.Client.GetMeAsync();
        Assert.Equal(1, me.Points);
        Assert.Single(me.Completed);
        Assert.Single(await RowsAsync(quest.Id), r => r.Status == SubmissionStatus.Approved);
    }

    // ---------- where the player is ----------

    [Fact]
    public async Task Too_far_away_is_rejected_without_calling_the_AI()
    {
        var (player, quest, spot) = await OneQuestAsync();
        var calls = factory.Verifier.Calls;

        var outcome = await SubmitAsync(player, quest.Id, NewPhoto(), North(spot, 1_000));

        Assert.Equal("rejected", outcome.Status);
        Assert.Equal("too_far", outcome.Reason);
        Assert.InRange(outcome.DistanceMeters!.Value, 950, 1_050);
        Assert.Equal(110, outcome.AllowedMeters); // 100 m radius + 10 m reported accuracy
        Assert.Equal(calls, factory.Verifier.Calls);
        Assert.Equal(0, (await player.Client.GetMeAsync()).Points);
        Assert.Equal(SubmissionStatus.Rejected, Assert.Single(await RowsAsync(quest.Id)).Status);
    }

    [Fact]
    public async Task A_little_reported_accuracy_gives_a_little_tolerance_but_not_unlimited()
    {
        var (player, quest, spot) = await OneQuestAsync();
        var at = North(spot, 170); // 70 m outside the 100 m radius

        var tight = await SubmitAsync(player, quest.Id, NewPhoto(), at, accuracy: 5);
        Assert.Equal("too_far", tight.Reason);

        var loose = await SubmitAsync(player, quest.Id, NewPhoto(), at, accuracy: 90);
        Assert.Equal("approved", loose.Status); // 100 + 90 m allowed
    }

    [Fact]
    public async Task The_tolerance_from_accuracy_is_capped()
    {
        var (player, quest, spot) = await OneQuestAsync();

        var outcome = await SubmitAsync(player, quest.Id, NewPhoto(), North(spot, 280), accuracy: 140);

        Assert.Equal("too_far", outcome.Reason);
        Assert.Equal(200, outcome.AllowedMeters); // 100 + at most 100
    }

    [Fact]
    public async Task A_very_weak_GPS_fix_is_not_counted_as_an_attempt()
    {
        var (player, quest, spot) = await OneQuestAsync();

        var outcome = await SubmitAsync(player, quest.Id, NewPhoto(), spot, accuracy: 400);

        Assert.Equal("gps_inaccurate", outcome.Reason);
        Assert.Empty(await RowsAsync(quest.Id));
        Assert.Equal("approved", (await SubmitAsync(player, quest.Id, NewPhoto(), spot, accuracy: 10)).Status);
    }

    [Fact]
    public async Task After_three_attempts_the_quest_is_closed_for_the_day()
    {
        var (player, quest, spot) = await OneQuestAsync();
        var far = North(spot, 2_000);
        for (var i = 0; i < 3; i++)
            Assert.Equal("too_far", (await SubmitAsync(player, quest.Id, NewPhoto(), far)).Reason);

        var fourth = await SubmitAsync(player, quest.Id, NewPhoto(), spot);

        Assert.Equal("too_many_attempts", fourth.Reason);
        Assert.Equal(0, (await player.Client.GetMeAsync()).Points);
    }

    // ---------- the photo ----------

    [Fact]
    public async Task The_AI_can_reject_a_photo_and_the_player_can_try_again()
    {
        var (player, quest, spot) = await OneQuestAsync();
        factory.Verifier.Behavior = _ => new PhotoVerdict(false, 85, "This is a parked car, not the fountain.", "fake");

        var rejected = await SubmitAsync(player, quest.Id, NewPhoto(), spot);
        factory.Verifier.Behavior = _ => new PhotoVerdict(true, 90, "Yes.", "fake");

        Assert.Equal("photo_rejected", rejected.Reason);
        Assert.Equal("This is a parked car, not the fountain.", rejected.Message);
        Assert.Equal(0, (await player.Client.GetMeAsync()).Points);
        Assert.Equal("approved", (await SubmitAsync(player, quest.Id, NewPhoto(), spot)).Status);
    }

    [Fact]
    public async Task An_unsure_approval_counts_as_a_rejection()
    {
        var (player, quest, spot) = await OneQuestAsync();
        factory.Verifier.Behavior = _ => new PhotoVerdict(true, 30, "Maybe.", "fake"); // below the 60 threshold

        var outcome = await SubmitAsync(player, quest.Id, NewPhoto(), spot);
        factory.Verifier.Behavior = _ => new PhotoVerdict(true, 90, "Yes.", "fake");

        Assert.Equal("photo_rejected", outcome.Reason);
    }

    [Fact]
    public async Task The_AI_is_told_what_the_place_is_and_never_sees_the_players_position()
    {
        var (player, quest, spot) = await OneQuestAsync();
        PhotoCheck? seen = null;
        factory.Verifier.Behavior = check => { seen = check; return new PhotoVerdict(true, 90, "Yes.", "fake"); };

        await SubmitAsync(player, quest.Id, NewPhoto(), spot);
        factory.Verifier.Behavior = _ => new PhotoVerdict(true, 90, "Yes.", "fake");

        Assert.NotNull(seen);
        Assert.Equal("Spot", seen!.TitleEn);
        Assert.NotEmpty(seen.Photo);
    }

    [Fact]
    public async Task A_photo_check_outage_is_a_503_that_costs_the_player_nothing()
    {
        var (player, quest, spot) = await OneQuestAsync();
        factory.Verifier.Behavior = _ => throw new VerifierUnavailableException("The photo check is down.");

        var response = await player.Client.PostAsync($"/api/quests/{quest.Id}/submit", Form(NewPhoto(), spot.Lat, spot.Lng));
        factory.Verifier.Behavior = _ => new PhotoVerdict(true, 90, "Yes.", "fake");

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Empty(await RowsAsync(quest.Id)); // not an attempt
        Assert.Equal(0, (await player.Client.GetMeAsync()).Points);
        Assert.Equal("approved", (await SubmitAsync(player, quest.Id, NewPhoto(), spot)).Status);
    }

    [Fact]
    public async Task A_file_that_is_not_a_picture_is_rejected_before_the_AI()
    {
        var (player, quest, spot) = await OneQuestAsync();
        var calls = factory.Verifier.Calls;

        var outcome = await SubmitAsync(player, quest.Id, System.Text.Encoding.UTF8.GetBytes("definitely not a jpeg"), spot);

        Assert.Equal("unreadable_image", outcome.Reason);
        Assert.Equal(calls, factory.Verifier.Calls);
        Assert.Empty(await RowsAsync(quest.Id));
    }

    [Fact]
    public async Task The_same_photo_cannot_be_used_for_a_second_quest()
    {
        factory.Clock.SetUtcNow(Morning);
        var site = NewSite();
        await AddPlaceAsync(North(site, 300), "Near");
        await AddPlaceAsync(North(site, 1_800), "Middle");
        var player = await factory.RegisterAsync();
        var quests = (await TodayAsync(player, site)).Quests;
        var photo = NewPhoto();

        Assert.Equal("approved", (await SubmitAsync(player, quests[0].Id, photo, North(site, 300))).Status);
        var second = await SubmitAsync(player, quests[1].Id, photo, North(site, 1_800));

        Assert.Equal("photo_reused", second.Reason);
        Assert.Equal(1, (await player.Client.GetMeAsync()).Points);
    }

    [Fact]
    public async Task A_resized_copy_of_a_used_photo_is_caught_and_so_is_another_players_copy()
    {
        var (first, firstQuest, firstSpot) = await OneQuestAsync();
        var seed = NextSeed();
        await SubmitAsync(first, firstQuest.Id, TestImages.Jpeg(seed, 1200, 1000), firstSpot);

        var (second, secondQuest, secondSpot) = await OneQuestAsync();
        var copy = await SubmitAsync(second, secondQuest.Id, TestImages.Jpeg(seed, 480, 400), secondSpot);

        Assert.Equal("photo_reused", copy.Reason);
        Assert.Equal(0, (await second.Client.GetMeAsync()).Points);
    }

    // ---------- days and streaks ----------

    [Fact]
    public async Task A_quest_from_yesterday_cannot_be_completed_today()
    {
        var (player, quest, spot) = await OneQuestAsync();
        factory.Clock.Advance(TimeSpan.FromDays(1));

        var outcome = await SubmitAsync(player, quest.Id, NewPhoto(), spot);

        Assert.Equal("not_today", outcome.Reason);
    }

    [Fact]
    public async Task The_streak_grows_across_days_and_restarts_after_a_missed_day()
    {
        factory.Clock.SetUtcNow(Morning);
        var site = NewSite();
        foreach (var meters in new[] { 250, 400, 1_700, 2_100, 4_200, 4_600, 300, 500, 1_900, 2_300, 4_300, 4_700 })
            await AddPlaceAsync(North(site, meters), $"Place {meters}");
        var player = await factory.RegisterAsync();

        async Task<SubmissionOutcome> CompleteEasyAsync()
        {
            var today = await TodayAsync(player, site);
            var quest = today.Quests.First();
            return await SubmitAsync(player, quest.Id, NewPhoto(), (quest.Place.Lat, quest.Place.Lng));
        }

        Assert.Equal(1, (await CompleteEasyAsync()).Streak);

        factory.Clock.Advance(TimeSpan.FromDays(1));
        Assert.Equal(2, (await CompleteEasyAsync()).Streak);
        Assert.Equal(2, (await player.Client.GetMeAsync()).Streak);

        factory.Clock.Advance(TimeSpan.FromDays(2)); // a day is missed
        Assert.Equal(0, (await player.Client.GetMeAsync()).Streak); // already shown as broken
        Assert.Equal(1, (await CompleteEasyAsync()).Streak);
    }

    [Fact]
    public async Task Finishing_a_second_quest_on_the_same_day_keeps_the_streak_and_adds_points()
    {
        factory.Clock.SetUtcNow(Morning);
        var site = NewSite();
        await AddPlaceAsync(North(site, 300), "Near");
        await AddPlaceAsync(North(site, 1_800), "Middle");
        var player = await factory.RegisterAsync();
        var quests = (await TodayAsync(player, site)).Quests;

        await SubmitAsync(player, quests[0].Id, NewPhoto(), North(site, 300));
        var second = await SubmitAsync(player, quests[1].Id, NewPhoto(), North(site, 1_800));

        Assert.Equal(1, second.Streak);
        Assert.Equal(3, second.PointsTotal); // 1 + 2
        Assert.Equal(1, second.PointsBefore);
    }

    // ---------- who may do what ----------

    [Fact]
    public async Task Unknown_quests_and_other_players_quests_are_404()
    {
        var (_, quest, spot) = await OneQuestAsync();
        var stranger = await factory.RegisterAsync();

        var other = await stranger.Client.PostAsync($"/api/quests/{quest.Id}/submit", Form(NewPhoto(), spot.Lat, spot.Lng));
        var unknown = await stranger.Client.PostAsync($"/api/quests/{Guid.NewGuid()}/submit", Form(NewPhoto(), spot.Lat, spot.Lng));

        Assert.Equal(HttpStatusCode.NotFound, other.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
    }

    [Fact]
    public async Task Broken_requests_are_400()
    {
        var (player, quest, spot) = await OneQuestAsync();
        var url = $"/api/quests/{quest.Id}/submit";

        Assert.Equal(HttpStatusCode.BadRequest, (await player.Client.PostAsync(url, Form(null, spot.Lat, spot.Lng))).StatusCode);      // no photo
        Assert.Equal(HttpStatusCode.BadRequest, (await player.Client.PostAsync(url, Form(NewPhoto(), 123, spot.Lng))).StatusCode);    // lat out of range
        Assert.Equal(HttpStatusCode.BadRequest, (await player.Client.PostAsync(url, Form(NewPhoto(), spot.Lat, spot.Lng, -5))).StatusCode); // negative accuracy
        Assert.Equal(HttpStatusCode.BadRequest, (await player.Client.PostAsJsonAsync(url, new { lat = 1 })).StatusCode);              // not multipart
        Assert.Empty(await RowsAsync(quest.Id));
    }

    [Fact]
    public async Task Only_the_owner_can_read_a_stored_photo_and_it_is_not_cacheable()
    {
        var (player, quest, spot) = await OneQuestAsync();
        var outcome = await SubmitAsync(player, quest.Id, NewPhoto(), spot);
        var stranger = await factory.RegisterAsync();
        var url = $"/api/submissions/{outcome.SubmissionId}/photo";

        var mine = await player.Client.GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, mine.StatusCode);
        Assert.Equal("image/jpeg", mine.Content.Headers.ContentType!.MediaType);
        Assert.Contains("no-store", mine.Headers.CacheControl!.ToString());
        Assert.NotEmpty(await mine.Content.ReadAsByteArrayAsync());

        Assert.Equal(HttpStatusCode.NotFound, (await stranger.Client.GetAsync(url)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.NewClient().GetAsync(url)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await player.Client.GetAsync($"/api/submissions/{outcome.SubmissionId}/photo?kind=selfie")).StatusCode); // none sent
    }

    [Fact]
    public async Task Admins_can_read_any_stored_photo()
    {
        var (player, quest, spot) = await OneQuestAsync();
        var outcome = await SubmitAsync(player, quest.Id, NewPhoto(), spot);

        var admin = await factory.RegisterAsync();
        var adminId = (await admin.Client.GetMeAsync()).Id;
        await factory.WithDbAsync(async db =>
        {
            var role = await db.Roles.FirstOrDefaultAsync(r => r.Name == "Admin");
            if (role is null)
            {
                role = new Microsoft.AspNetCore.Identity.IdentityRole<Guid>("Admin") { Id = Guid.NewGuid(), NormalizedName = "ADMIN" };
                db.Roles.Add(role);
            }
            db.UserRoles.Add(new Microsoft.AspNetCore.Identity.IdentityUserRole<Guid> { UserId = adminId, RoleId = role.Id });
            await db.SaveChangesAsync();
        });
        var login = await factory.NewClient().PostAsJsonAsync("/api/auth/login", new { email = admin.Email, password = admin.Password });
        var token = (await login.Content.ReadFromJsonAsync<AuthBody>())!.Token;

        var response = await factory.NewClient(token).GetAsync($"/api/submissions/{outcome.SubmissionId}/photo");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    // ---------- the app can no longer cheat ----------

    [Fact]
    public async Task Without_ever_submitting_a_photo_a_player_has_no_points()
    {
        var player = await factory.RegisterAsync();
        await player.Client.PutAsJsonAsync("/api/me/settings", new { cityId = "tbilisi", onboarded = true, points = 500 });

        var me = await player.Client.GetMeAsync();

        Assert.Equal(0, me.Points);
        Assert.Empty(me.Completed);
    }
}

/// <summary>The daily AI spending cap: once reached, new photos wait until tomorrow instead of costing money.</summary>
public class AiDailyCapFactory : SubmissionFactory
{
    public AiDailyCapFactory()
    {
        Verifier.Name = AnthropicPhotoVerifier.VerifierName;
        Verifier.Behavior = _ => new PhotoVerdict(true, 90, "Yes.", AnthropicPhotoVerifier.VerifierName);
    }
    protected override Dictionary<string, string?> ExtraSettings() => new() { ["Verification:DailyAiLimit"] = "1" };
}

public class AiDailyCapTests(AiDailyCapFactory factory) : IClassFixture<AiDailyCapFactory>
{
    [Fact]
    public async Task After_the_daily_limit_checks_answer_503()
    {
        factory.Clock.SetUtcNow(DateTimeOffset.Parse("2026-11-10T08:00:00Z"));
        var site = (Lat: 12.0, Lng: 12.0);
        await factory.WithDbAsync(async db =>
        {
            db.Places.Add(new Place { Source = PlaceSource.Curated, TitleEn = "A", TitleKa = "A", Lat = site.Lat + 0.002, Lng = site.Lng, IsActive = true });
            db.Places.Add(new Place { Source = PlaceSource.Curated, TitleEn = "B", TitleKa = "B", Lat = site.Lat + 0.016, Lng = site.Lng, IsActive = true });
            await db.SaveChangesAsync();
        });
        var player = await factory.RegisterAsync();
        var url = string.Create(CultureInfo.InvariantCulture, $"/api/quests/today?lat={site.Lat}&lng={site.Lng}");
        var quests = (await player.Client.GetFromJsonAsync<TodayQuestsResponse>(url))!.Quests;

        var first = await player.Client.PostAsync($"/api/quests/{quests[0].Id}/submit",
            MultipartFor(TestImages.Jpeg(501), quests[0].Place.Lat, quests[0].Place.Lng));
        var second = await player.Client.PostAsync($"/api/quests/{quests[1].Id}/submit",
            MultipartFor(TestImages.Jpeg(502), quests[1].Place.Lat, quests[1].Place.Lng));

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, second.StatusCode);
        Assert.Equal(1, factory.Verifier.Calls);
    }

    private static MultipartFormDataContent MultipartFor(byte[] photo, double lat, double lng)
    {
        var form = new MultipartFormDataContent();
        form.Add(new ByteArrayContent(photo), "photo", "p.jpg");
        form.Add(new StringContent(lat.ToString(CultureInfo.InvariantCulture)), "lat");
        form.Add(new StringContent(lng.ToString(CultureInfo.InvariantCulture)), "lng");
        form.Add(new StringContent("10"), "accuracy");
        return form;
    }
}

/// <summary>No AI key and GPS-only mode off: photos must never be waved through.</summary>
public class UnconfiguredVerifierFactory : LanternFactory
{
    protected override Dictionary<string, string?> ExtraSettings() => new()
    {
        ["Verification:AllowGpsOnly"] = "false",
        ["Anthropic:ApiKey"] = "",
    };
}

public class UnconfiguredVerifierTests(UnconfiguredVerifierFactory factory) : IClassFixture<UnconfiguredVerifierFactory>
{
    [Fact]
    public async Task Without_a_verifier_a_photo_is_never_accepted()
    {
        factory.Clock.SetUtcNow(DateTimeOffset.Parse("2026-11-10T08:00:00Z"));
        await factory.WithDbAsync(async db =>
        {
            db.Places.Add(new Place { Source = PlaceSource.Curated, TitleEn = "A", TitleKa = "A", Lat = 20.002, Lng = 20.0, IsActive = true });
            await db.SaveChangesAsync();
        });
        var player = await factory.RegisterAsync();
        var quest = (await player.Client.GetFromJsonAsync<TodayQuestsResponse>("/api/quests/today?lat=20&lng=20"))!.Quests.Single();
        var form = new MultipartFormDataContent
        {
            { new ByteArrayContent(TestImages.Jpeg(601)), "photo", "p.jpg" },
            { new StringContent("20.002", System.Text.Encoding.UTF8), "lat" },
            { new StringContent("20", System.Text.Encoding.UTF8), "lng" },
            { new StringContent("10"), "accuracy" },
        };

        var response = await player.Client.PostAsync($"/api/quests/{quest.Id}/submit", form);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal(0, (await player.Client.GetMeAsync()).Points);
    }
}

/// <summary>A player can only send so many photos per hour.</summary>
public class RateLimitFactory : SubmissionFactory
{
    protected override Dictionary<string, string?> ExtraSettings() => new() { ["RateLimit:SubmitPerHour"] = "2" };
}

public class SubmissionRateLimitTests(RateLimitFactory factory) : IClassFixture<RateLimitFactory>
{
    [Fact]
    public async Task The_third_upload_in_an_hour_is_429_and_other_players_are_unaffected()
    {
        var player = await factory.RegisterAsync();
        var other = await factory.RegisterAsync();
        var url = $"/api/quests/{Guid.NewGuid()}/submit";
        HttpContent Body() => new StringContent("{}", System.Text.Encoding.UTF8, "application/json");

        Assert.Equal(HttpStatusCode.BadRequest, (await player.Client.PostAsync(url, Body())).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await player.Client.PostAsync(url, Body())).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await player.Client.PostAsync(url, Body())).StatusCode);

        Assert.Equal(HttpStatusCode.BadRequest, (await other.Client.PostAsync(url, Body())).StatusCode);
    }
}

/// <summary>Development mode: no AI key, GPS-only switched on, real disk store (in a temp folder).</summary>
public class GpsOnlyFactory : LanternFactory
{
    private readonly string _photos = Path.Combine(Path.GetTempPath(), $"lantern-photos-{Guid.NewGuid():N}");

    protected override Dictionary<string, string?> ExtraSettings() => new()
    {
        ["Verification:AllowGpsOnly"] = "true",
        ["Anthropic:ApiKey"] = "",
        ["Storage:PhotosPath"] = _photos,
    };

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing && Directory.Exists(_photos)) Directory.Delete(_photos, recursive: true);
    }
}

public class GpsOnlyTests(GpsOnlyFactory factory) : IClassFixture<GpsOnlyFactory>
{
    [Fact]
    public async Task Without_an_AI_key_a_photo_at_the_spot_is_accepted_in_development_mode()
    {
        factory.Clock.SetUtcNow(DateTimeOffset.Parse("2026-11-10T08:00:00Z"));
        await factory.WithDbAsync(async db =>
        {
            db.Places.Add(new Place { Source = PlaceSource.Curated, TitleEn = "A", TitleKa = "A", Lat = -33.002, Lng = 70.0, IsActive = true });
            await db.SaveChangesAsync();
        });
        var player = await factory.RegisterAsync();
        var quest = (await player.Client.GetFromJsonAsync<TodayQuestsResponse>("/api/quests/today?lat=-33&lng=70"))!.Quests.Single();
        var form = new MultipartFormDataContent
        {
            { new ByteArrayContent(TestImages.Jpeg(701)), "photo", "p.jpg" },
            { new StringContent("-33.002"), "lat" },
            { new StringContent("70"), "lng" },
            { new StringContent("10"), "accuracy" },
        };

        var response = await player.Client.PostAsync($"/api/quests/{quest.Id}/submit", form);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var outcome = (await response.Content.ReadFromJsonAsync<SubmissionOutcome>())!;
        Assert.Equal("approved", outcome.Status);
        Assert.Equal(1, (await player.Client.GetMeAsync()).Points);

        var photo = await player.Client.GetAsync($"/api/submissions/{outcome.SubmissionId}/photo");
        Assert.Equal(HttpStatusCode.OK, photo.StatusCode); // really stored on disk and readable back
    }
}
