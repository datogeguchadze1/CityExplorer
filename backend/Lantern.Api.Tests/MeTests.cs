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

    // ---------- settings ----------

    [Fact]
    public async Task Settings_round_trip()
    {
        var player = await factory.RegisterAsync();

        var save = await player.Client.SetSettingsAsync(city: "tbilisi", onboarded: true);
        Assert.Equal(HttpStatusCode.NoContent, save.StatusCode);

        var me = await player.Client.GetMeAsync();
        Assert.Equal("tbilisi", me.CityId);
        Assert.True(me.Onboarded);
        Assert.Equal(0, me.Points);
        Assert.Equal(0, me.Streak);
        Assert.Equal(0m, me.Km);
        Assert.Empty(me.Completed);
    }

    [Theory]
    [InlineData("paris")]
    [InlineData("batumi")]  // not playable for now
    [InlineData("rustavi")]
    public async Task Settings_reject_a_city_that_is_not_available(string city)
    {
        var player = await factory.RegisterAsync();

        var response = await player.Client.SetSettingsAsync(city: city);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("tbilisi", (await player.Client.GetMeAsync()).CityId);
    }

    [Fact]
    public async Task The_app_can_no_longer_write_points_streak_or_completions()
    {
        var player = await factory.RegisterAsync();

        // Old endpoints are gone, and extra fields on the settings call are ignored.
        var oldProgress = await player.Client.PutAsJsonAsync("/api/me/progress", new { points = 999 });
        Assert.True(oldProgress.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.MethodNotAllowed);
        var oldCompletions = await player.Client.PostAsJsonAsync("/api/me/completions", new { items = new[] { new { questId = "x", points = 3 } } });
        Assert.True(oldCompletions.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.MethodNotAllowed);

        await player.Client.PutAsJsonAsync("/api/me/settings", new { cityId = "tbilisi", onboarded = true, points = 999, streak = 50, km = 99 });

        var me = await player.Client.GetMeAsync();
        Assert.Equal(0, me.Points);
        Assert.Equal(0, me.Streak);
        Assert.Equal(0m, me.Km);
    }
}
