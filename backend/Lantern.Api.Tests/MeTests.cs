using System.Net;
using System.Net.Http.Json;
using Lantern.Api.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Lantern.Api.Tests;

public class MeTests(LanternFactory factory) : IClassFixture<LanternFactory>
{
    // ---------- nickname ----------

    [Theory]
    [InlineData("")]
    [InlineData("ab")]
    [InlineData("this nickname is way too long")]
    [InlineData("bad!name")]
    [InlineData("<script>")]
    public async Task Nickname_rejects_invalid_values(string nickname)
    {
        var player = await factory.RegisterAsync();

        var response = await player.Client.SetNicknameAsync(nickname);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Null((await player.Client.GetMeAsync()).Nickname);
    }

    [Fact]
    public async Task Nickname_is_trimmed_and_whitespace_collapsed()
    {
        var player = await factory.RegisterAsync();

        var response = await player.Client.SetNicknameAsync($"  Cool   {Guid.NewGuid():N}"[..14]);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var saved = (await player.Client.GetMeAsync()).Nickname!;
        Assert.DoesNotContain("  ", saved);
        Assert.Equal(saved.Trim(), saved);
    }

    [Fact]
    public async Task Nickname_accepts_georgian_letters()
    {
        var player = await factory.RegisterAsync();

        var response = await player.Client.SetNicknameAsync($"ნიკა_{Guid.NewGuid():N}"[..10]);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Nickname_must_be_unique_ignoring_case_but_the_owner_can_change_its_case()
    {
        var name = $"Hero{Guid.NewGuid():N}"[..12];
        var first = await factory.RegisterAsync();
        var second = await factory.RegisterAsync();

        Assert.Equal(HttpStatusCode.OK, (await first.Client.SetNicknameAsync(name)).StatusCode);

        var clash = await second.Client.SetNicknameAsync(name.ToUpperInvariant());
        Assert.Equal(HttpStatusCode.Conflict, clash.StatusCode);
        Assert.Null((await second.Client.GetMeAsync()).Nickname);

        // The owner may re-save or re-case their own nickname.
        Assert.Equal(HttpStatusCode.OK, (await first.Client.SetNicknameAsync(name.ToUpperInvariant())).StatusCode);
        Assert.Equal(name.ToUpperInvariant(), (await first.Client.GetMeAsync()).Nickname);
    }

    // ---------- progress ----------

    [Fact]
    public async Task Progress_round_trips_and_is_normalised()
    {
        var player = await factory.RegisterAsync();

        var save = await player.Client.SetProgressAsync(
            points: 7, city: "batumi", streak: 4, km: 4.25m, days: [10, 9, 10], unlocked: ["food-5", "food-5"]);
        Assert.Equal(HttpStatusCode.NoContent, save.StatusCode);

        var me = await player.Client.GetMeAsync();
        Assert.Equal("batumi", me.CityId);
        Assert.Equal(7, me.Points);
        Assert.Equal(4, me.Streak);
        Assert.Equal(4.3m, me.Km); // halves round up, like the browser does
        Assert.Equal([9, 10], me.Days); // distinct and sorted
        Assert.Equal(["food-5"], me.Unlocked);
        Assert.True(me.Onboarded);
    }

    [Theory]
    [InlineData("paris", 1, 1, 1.0, 1, 0)]      // unknown city
    [InlineData("tbilisi", -1, 1, 1.0, 1, 0)]   // negative points
    [InlineData("tbilisi", 1, -1, 1.0, 1, 0)]   // negative streak
    [InlineData("tbilisi", 1, 1, -1.0, 1, 0)]   // negative km
    [InlineData("tbilisi", 1, 1, 1.0, 0, 0)]    // day 0
    [InlineData("tbilisi", 1, 1, 1.0, 32, 0)]   // day 32
    [InlineData("tbilisi", 2_000_000, 1, 1.0, 1, 0)] // absurd points
    [InlineData("tbilisi", 1, 1, 1.0, 1, 99)]   // unlocked id too long
    public async Task Progress_rejects_out_of_range_values(string city, int points, int streak, double km, int day, int longUnlockedLength)
    {
        var player = await factory.RegisterAsync();
        string[]? unlocked = longUnlockedLength > 0 ? [new string('x', longUnlockedLength)] : null;

        var response = await player.Client.SetProgressAsync(points, city, streak, (decimal)km, [day], unlocked);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(0, (await player.Client.GetMeAsync()).Points); // nothing was saved
    }

    // ---------- completions ----------

    [Fact]
    public async Task Completions_are_idempotent_and_points_are_clamped()
    {
        var player = await factory.RegisterAsync();
        var items = new object[]
        {
            new { questId = "near-2026-11-10-easy-roofs", points = 1 },
            new { questId = "near-2026-11-10-hard-cat", points = 99 }, // cheating attempt: clamped to 3
            new { questId = "near-2026-11-10-easy-roofs", points = 1 }, // duplicate inside one request
        };

        Assert.Equal(HttpStatusCode.NoContent, (await player.Client.PostAsJsonAsync("/api/me/completions", new { items })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await player.Client.PostAsJsonAsync("/api/me/completions", new { items })).StatusCode);

        var me = await player.Client.GetMeAsync();
        Assert.Equal(["near-2026-11-10-easy-roofs", "near-2026-11-10-hard-cat"], me.Completed.Order().ToList());

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<LanternDbContext>();
        var rows = await db.Completions.Where(c => c.UserId == me.Id).ToListAsync();
        Assert.Equal(2, rows.Count);
        Assert.Equal(3, rows.Single(r => r.QuestId.EndsWith("hard-cat")).Points);
    }

    [Fact]
    public async Task Completions_are_per_player()
    {
        var one = await factory.RegisterAsync();
        var two = await factory.RegisterAsync();
        var items = new[] { new { questId = "shared-quest", points = 2 } };

        await one.Client.PostAsJsonAsync("/api/me/completions", new { items });

        Assert.Empty((await two.Client.GetMeAsync()).Completed);
        Assert.Equal(HttpStatusCode.NoContent, (await two.Client.PostAsJsonAsync("/api/me/completions", new { items })).StatusCode);
        Assert.Contains("shared-quest", (await two.Client.GetMeAsync()).Completed);
    }

    [Fact]
    public async Task Completions_reject_bad_requests()
    {
        var player = await factory.RegisterAsync();

        var empty = await player.Client.PostAsJsonAsync("/api/me/completions", new { items = Array.Empty<object>() });
        Assert.Equal(HttpStatusCode.BadRequest, empty.StatusCode);

        var badId = await player.Client.PostAsJsonAsync("/api/me/completions", new { items = new[] { new { questId = "has space", points = 1 } } });
        Assert.Equal(HttpStatusCode.BadRequest, badId.StatusCode);

        var tooLong = await player.Client.PostAsJsonAsync("/api/me/completions", new { items = new[] { new { questId = new string('a', 65), points = 1 } } });
        Assert.Equal(HttpStatusCode.BadRequest, tooLong.StatusCode);

        var tooMany = await player.Client.PostAsJsonAsync("/api/me/completions",
            new { items = Enumerable.Range(0, 51).Select(i => new { questId = $"q{i}", points = 1 }).ToArray() });
        Assert.Equal(HttpStatusCode.BadRequest, tooMany.StatusCode);
    }
}
