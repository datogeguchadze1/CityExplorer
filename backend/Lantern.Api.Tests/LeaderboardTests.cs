using System.Net;
using System.Net.Http.Json;

namespace Lantern.Api.Tests;

/// <summary>Seeds a known set of players once, then every test reads the same ranking.</summary>
public class LeaderboardFixture : LanternFactory, IAsyncLifetime
{
    public async Task InitializeAsync()
    {
        await SeedAsync("Zoe", points: 10, city: "tbilisi");
        await SeedAsync("Anna", points: 10, city: "tbilisi");   // ties with Zoe: Anna sorts first
        await SeedAsync("Bob", points: 25, city: "batumi");
        await SeedAsync("Cara", points: 0, city: "rustavi");     // no points: hidden
        await SeedAsync(null, points: 50, city: "tbilisi");      // no nickname: hidden
    }

    // Explicit, so it does not hide WebApplicationFactory.DisposeAsync (which still cleans up the database).
    Task IAsyncLifetime.DisposeAsync() => Task.CompletedTask;

    private async Task SeedAsync(string? nickname, int points, string city)
    {
        var player = await RegisterAsync();
        if (nickname is not null) (await player.Client.SetNicknameAsync(nickname)).EnsureSuccessStatusCode();
        (await player.Client.SetProgressAsync(points, city)).EnsureSuccessStatusCode();
    }
}

public class LeaderboardTests(LeaderboardFixture factory) : IClassFixture<LeaderboardFixture>
{
    [Fact]
    public async Task Lists_only_players_with_a_nickname_and_points_best_first()
    {
        var rows = await factory.NewClient().GetFromJsonAsync<List<LeaderboardRow>>("/api/leaderboard");

        Assert.Equal(["Bob", "Anna", "Zoe"], rows!.Select(r => r.Nickname).ToArray()); // ties broken by name
        Assert.Equal([25, 10, 10], rows!.Select(r => r.Points).ToArray());
    }

    [Fact]
    public async Task Is_public_and_exposes_only_the_four_public_fields()
    {
        var response = await factory.NewClient().GetAsync("/api/leaderboard");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode); // no token needed
        var json = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("@", json);          // no email addresses
        Assert.DoesNotContain("userId", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("\"id\"", json, StringComparison.OrdinalIgnoreCase);

        var first = System.Text.Json.JsonDocument.Parse(json).RootElement[0];
        Assert.Equal(
            ["cityId", "nickname", "points", "streak"],
            first.EnumerateObject().Select(p => p.Name).Order().ToArray());
    }

    [Theory]
    [InlineData("tbilisi", new[] { "Anna", "Zoe" })]
    [InlineData("batumi", new[] { "Bob" })]
    [InlineData("rustavi", new string[0])] // her only player has 0 points
    public async Task Can_be_filtered_by_city(string city, string[] expected)
    {
        var rows = await factory.NewClient().GetFromJsonAsync<List<LeaderboardRow>>($"/api/leaderboard?city={city}");

        Assert.Equal(expected, rows!.Select(r => r.Nickname).ToArray());
    }

    [Fact]
    public async Task Rejects_an_unknown_city()
    {
        var response = await factory.NewClient().GetAsync("/api/leaderboard?city=paris");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

}

/// <summary>Changes the ranking, so it gets its own database instead of the shared seeded one.</summary>
public class LeaderboardLifecycleTests(LanternFactory factory) : IClassFixture<LanternFactory>
{
    [Fact]
    public async Task A_player_appears_after_choosing_a_nickname_and_earning_points()
    {
        var player = await factory.RegisterAsync();
        await player.Client.SetProgressAsync(points: 99, city: "rustavi");

        var before = await factory.NewClient().GetFromJsonAsync<List<LeaderboardRow>>("/api/leaderboard?city=rustavi");
        Assert.Empty(before!); // points but no nickname yet

        await player.Client.SetNicknameAsync("Latecomer");

        var after = await factory.NewClient().GetFromJsonAsync<List<LeaderboardRow>>("/api/leaderboard?city=rustavi");
        var only = Assert.Single(after!);
        Assert.Equal(new LeaderboardRow("Latecomer", "rustavi", 99, 1), only);
    }
}
