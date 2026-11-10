using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Lantern.Api.Data.Entities;
using Lantern.Api.Dtos;
using Lantern.Api.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Lantern.Api.Tests;

public class AccountTests(SubmissionFactory factory) : IClassFixture<SubmissionFactory>
{
    private static int _site = 300;

    /// <summary>A player who has completed one quest with a photo (so there is data, photos and a ranking entry to remove).</summary>
    private async Task<(TestPlayer Player, Guid SubmissionId)> PlayerWithDataAsync(string? nickname = null)
    {
        factory.Clock.SetUtcNow(DateTimeOffset.Parse("2026-11-10T08:00:00Z"));
        var n = Interlocked.Increment(ref _site);
        var lat = 10.0 + (n - 300) * 0.25;
        var lng = 60.0 + (n - 300) * 0.5;
        await factory.WithDbAsync(async db =>
        {
            db.Places.Add(new Place { Source = PlaceSource.Curated, TitleEn = "Acct", TitleKa = "Acct", Lat = lat + 0.0027, Lng = lng, IsActive = true });
            await db.SaveChangesAsync();
        });
        var player = await factory.RegisterAsync();
        if (nickname is not null) (await player.Client.SetNicknameAsync(nickname)).EnsureSuccessStatusCode();
        var today = (await player.Client.GetFromJsonAsync<TodayQuestsResponse>(
            string.Create(CultureInfo.InvariantCulture, $"/api/quests/today?lat={lat}&lng={lng}")))!;
        var quest = today.Quests.Single();
        var form = new MultipartFormDataContent
        {
            { new ByteArrayContent(TestImages.Jpeg(Random.Shared.Next(1_000_000))), "photo", "p.jpg" },
            { new StringContent(quest.Place.Lat.ToString(CultureInfo.InvariantCulture)), "lat" },
            { new StringContent(quest.Place.Lng.ToString(CultureInfo.InvariantCulture)), "lng" },
            { new StringContent("10"), "accuracy" },
        };
        var response = await player.Client.PostAsync($"/api/quests/{quest.Id}/submit", form);
        var outcome = (await response.Content.ReadFromJsonAsync<SubmissionOutcome>())!;
        Assert.Equal("approved", outcome.Status);
        return (player, outcome.SubmissionId!.Value);
    }

    private static Task<HttpResponseMessage> DeleteAsync(HttpClient client, object? body) =>
        client.SendAsync(new HttpRequestMessage(HttpMethod.Delete, "/api/me") { Content = JsonContent.Create(body) });

    // ---------- export ----------

    [Fact]
    public async Task The_export_holds_the_players_own_data_and_nothing_secret_or_foreign()
    {
        var (player, submissionId) = await PlayerWithDataAsync("Exporter");
        var other = await factory.RegisterAsync();

        var response = await player.Client.GetAsync("/api/me/export");
        var json = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("no-store", response.Headers.CacheControl!.ToString());
        using var doc = JsonDocument.Parse(json);
        Assert.Equal(player.Email, doc.RootElement.GetProperty("account").GetProperty("email").GetString());
        Assert.Equal("Exporter", doc.RootElement.GetProperty("profile").GetProperty("nickname").GetString());
        Assert.Equal(submissionId, doc.RootElement.GetProperty("submissions")[0].GetProperty("id").GetGuid());
        Assert.Equal(1, doc.RootElement.GetProperty("completions").GetArrayLength());
        Assert.DoesNotContain("password", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(other.Email, json);
    }

    [Fact]
    public async Task The_export_needs_sign_in()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.NewClient().GetAsync("/api/me/export")).StatusCode);
    }

    // ---------- deletion ----------

    [Fact]
    public async Task Deleting_needs_the_confirmation_word_and_the_right_password()
    {
        var player = await factory.RegisterAsync();

        Assert.Equal(HttpStatusCode.BadRequest, (await DeleteAsync(player.Client, new { password = player.Password })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await DeleteAsync(player.Client, new { confirm = "delete", password = player.Password })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await DeleteAsync(player.Client, new { confirm = "DELETE", password = "wrong-one" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await DeleteAsync(player.Client, new { confirm = "DELETE" })).StatusCode);

        Assert.Equal(player.Email, (await player.Client.GetMeAsync()).Email); // still there
    }

    [Fact]
    public async Task Deleting_removes_the_account_the_data_the_ranking_entry_and_the_photos_but_nobody_elses()
    {
        var (player, submissionId) = await PlayerWithDataAsync("Goner" + Random.Shared.Next(1000, 9999));
        var (keeper, keeperSubmission) = await PlayerWithDataAsync("Keeper" + Random.Shared.Next(1000, 9999));
        var me = await player.Client.GetMeAsync();
        var storedBefore = factory.Store.Files.Count;
        var photoKey = await factory.WithDbAsync(db => db.Submissions.Where(s => s.Id == submissionId).Select(s => s.PhotoPath).SingleAsync());
        Assert.True(factory.Store.Files.ContainsKey(photoKey!));

        var response = await DeleteAsync(player.Client, new { confirm = "DELETE", password = player.Password });

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.False(factory.Store.Files.ContainsKey(photoKey!));
        Assert.Equal(storedBefore - 1, factory.Store.Files.Count);
        await factory.WithDbAsync(async db =>
        {
            Assert.False(await db.Users.AnyAsync(u => u.Id == me.Id));
            Assert.False(await db.Profiles.AnyAsync(p => p.UserId == me.Id));
            Assert.False(await db.Submissions.AnyAsync(s => s.UserId == me.Id));
            Assert.False(await db.DailyQuests.AnyAsync(q => q.UserId == me.Id));
            Assert.False(await db.Completions.AnyAsync(c => c.UserId == me.Id));
            Assert.False(await db.RefreshTokens.AnyAsync(t => t.UserId == me.Id));
        });

        // The old sign-in is dead everywhere and the password no longer works.
        Assert.Equal(HttpStatusCode.Unauthorized, (await player.Client.GetAsync("/api/me")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await factory.NewClient().PostAsJsonAsync("/api/auth/login", new { email = player.Email, password = player.Password })).StatusCode);
        var ranking = await factory.NewClient().GetFromJsonAsync<List<LeaderboardRow>>("/api/leaderboard");
        Assert.DoesNotContain(ranking!, r => r.Nickname.StartsWith("Goner"));
        Assert.Contains(ranking!, r => r.Nickname.StartsWith("Keeper"));

        // Someone else's data is untouched.
        Assert.Equal(1, (await keeper.Client.GetMeAsync()).Points);
        Assert.Equal(HttpStatusCode.OK, (await keeper.Client.GetAsync($"/api/submissions/{keeperSubmission}/photo")).StatusCode);
    }

    [Fact]
    public async Task The_same_email_can_sign_up_again_after_deleting()
    {
        var player = await factory.RegisterAsync();
        await DeleteAsync(player.Client, new { confirm = "DELETE", password = player.Password });

        var again = await factory.NewClient().PostAsJsonAsync("/api/auth/register", new { email = player.Email, password = "secret1" });

        Assert.Equal(HttpStatusCode.OK, again.StatusCode);
    }

    // ---------- retention ----------

    [Fact]
    public async Task Photos_and_positions_are_cleared_after_the_retention_period_but_the_points_stay()
    {
        var (player, submissionId) = await PlayerWithDataAsync();
        var (recentPlayer, recentSubmission) = await PlayerWithDataAsync();
        var photoKey = await factory.WithDbAsync(db => db.Submissions.Where(s => s.Id == submissionId).Select(s => s.PhotoPath).SingleAsync());
        await factory.WithDbAsync(async db =>
        {
            await db.Submissions.Where(s => s.Id == submissionId)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.CreatedAt, DateTime.UtcNow.AddDays(-100)));
        });

        using (var scope = factory.Services.CreateScope())
            Assert.Equal(1, await scope.ServiceProvider.GetRequiredService<RetentionJob>().RunOnceAsync());

        await factory.WithDbAsync(async db =>
        {
            var old = await db.Submissions.AsNoTracking().SingleAsync(s => s.Id == submissionId);
            Assert.Null(old.PhotoPath);
            Assert.Null(old.Lat);
            Assert.Null(old.Lng);
            Assert.Equal(SubmissionStatus.Approved, old.Status);
            var recent = await db.Submissions.AsNoTracking().SingleAsync(s => s.Id == recentSubmission);
            Assert.NotNull(recent.PhotoPath);
            Assert.NotNull(recent.Lat);
        });
        Assert.False(factory.Store.Files.ContainsKey(photoKey!));
        Assert.Equal(1, (await player.Client.GetMeAsync()).Points);
        Assert.Equal(HttpStatusCode.NotFound, (await player.Client.GetAsync($"/api/submissions/{submissionId}/photo")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await recentPlayer.Client.GetAsync($"/api/submissions/{recentSubmission}/photo")).StatusCode);

        using var again = factory.Services.CreateScope();
        Assert.Equal(0, await again.ServiceProvider.GetRequiredService<RetentionJob>().RunOnceAsync()); // nothing left to do
    }
}
