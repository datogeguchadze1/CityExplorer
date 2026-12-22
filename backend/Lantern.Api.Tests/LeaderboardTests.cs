using System.Net;
using System.Net.Http.Json;
using Lantern.Api.Data.Entities;
using Lantern.Api.Dtos;
using Microsoft.EntityFrameworkCore;

namespace Lantern.Api.Tests;

/// <summary>Seeds a known set of players once, then every test reads the same ranking.</summary>
public class LeaderboardFixture : LanternFactory, IAsyncLifetime
{
    public async Task InitializeAsync()
    {
        await SeedAsync("Zoe", points: 10);
        await SeedAsync("Anna", points: 10);   // ties with Zoe: Anna sorts first
        await SeedAsync("Bob", points: 25);
        await SeedAsync("Cara", points: 0);     // no points: hidden
        await SeedAsync(null, points: 50);      // no nickname: hidden
    }

    // Explicit, so it does not hide WebApplicationFactory.DisposeAsync (which still cleans up the database).
    Task IAsyncLifetime.DisposeAsync() => Task.CompletedTask;

    private async Task SeedAsync(string? nickname, int points)
    {
        var player = await RegisterAsync();
        if (nickname is not null) (await player.Client.SetNicknameAsync(nickname)).EnsureSuccessStatusCode();
        await GivePointsAsync(player, points);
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

    [Fact]
    public async Task All_time_is_the_default_scope()
    {
        var implicitScope = await factory.NewClient().GetFromJsonAsync<List<LeaderboardRow>>("/api/leaderboard");
        var explicitScope = await factory.NewClient().GetFromJsonAsync<List<LeaderboardRow>>("/api/leaderboard?scope=all");

        Assert.Equal(implicitScope, explicitScope);
    }

    [Theory]
    [InlineData("forever")]
    [InlineData("7")]
    [InlineData("")]
    public async Task An_unknown_scope_is_a_400(string scope)
    {
        var response = await factory.NewClient().GetAsync($"/api/leaderboard?scope={scope}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task A_season_board_with_no_season_running_is_a_404_not_an_empty_list()
    {
        var response = await factory.NewClient().GetAsync("/api/leaderboard?scope=season");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}

/// <summary>Changes the ranking, so it gets its own database instead of the shared seeded one.</summary>
public class LeaderboardLifecycleTests(LanternFactory factory) : IClassFixture<LanternFactory>
{
    [Fact]
    public async Task A_player_appears_after_choosing_a_nickname_and_earning_points()
    {
        var player = await factory.RegisterAsync();
        await factory.GivePointsAsync(player, 99);

        var before = await factory.NewClient().GetFromJsonAsync<List<LeaderboardRow>>("/api/leaderboard");
        Assert.Empty(before!); // points but no nickname yet

        await player.Client.SetNicknameAsync("Latecomer");

        var after = await factory.NewClient().GetFromJsonAsync<List<LeaderboardRow>>("/api/leaderboard");
        var only = Assert.Single(after!);
        Assert.Equal(new LeaderboardRow("Latecomer", "tbilisi", 99, 0), only);
    }
}

/// <summary>Week and season boards: summed from completions by Georgian date, with an admin who sets the seasons.</summary>
public class SeasonFactory : LanternFactory
{
    public const string AdminEmail = "season-admin@lantern.test";
    protected override Dictionary<string, string?> ExtraSettings() => new() { ["Admin:Email"] = AdminEmail };
}

public class SeasonBoardTests(SeasonFactory factory) : IClassFixture<SeasonFactory>
{
    // Tuesday 10 Nov 2026, 12:00 in Georgia. The week is Monday 9th to Sunday 15th.
    private static readonly DateTimeOffset Tuesday = DateTimeOffset.Parse("2026-11-10T08:00:00Z");
    private static int _quest;

    /// <summary>A Georgian local time (UTC+4) as the UTC moment stored in the database.</summary>
    private static DateTime Georgia(string local) => DateTime.SpecifyKind(DateTime.Parse(local).AddHours(-4), DateTimeKind.Utc);

    private async Task<TestPlayer> PlayerAsync(string nickname)
    {
        var player = await factory.RegisterAsync();
        (await player.Client.SetNicknameAsync(nickname)).EnsureSuccessStatusCode();
        return player;
    }

    private async Task EarnAsync(TestPlayer player, int points, string georgiaTime)
    {
        var id = (await player.Client.GetMeAsync()).Id;
        await factory.WithDbAsync(async db =>
        {
            db.Completions.Add(new Completion
            {
                UserId = id,
                QuestId = $"seed-{Interlocked.Increment(ref _quest)}",
                Points = points,
                CompletedAt = Georgia(georgiaTime),
            });
            await db.SaveChangesAsync();
        });
    }

    private async Task<List<LeaderboardRow>> BoardAsync(string scope) =>
        (await factory.NewClient().GetFromJsonAsync<List<LeaderboardRow>>($"/api/leaderboard?scope={scope}"))!;

    private async Task<HttpClient> AdminAsync()
    {
        var response = await factory.NewClient().PostAsJsonAsync("/api/auth/register", new { email = SeasonFactory.AdminEmail, password = "secret1" });
        if (response.StatusCode == HttpStatusCode.Conflict)
            response = await factory.NewClient().PostAsJsonAsync("/api/auth/login", new { email = SeasonFactory.AdminEmail, password = "secret1" });
        response.EnsureSuccessStatusCode();
        return factory.NewClient((await response.Content.ReadFromJsonAsync<AuthBody>())!.Token);
    }

    private async Task ClearSeasonsAsync() =>
        await factory.WithDbAsync(db => db.Seasons.ExecuteDeleteAsync());

    // ---------- the weekly board ----------

    [Fact]
    public async Task The_week_board_counts_only_points_earned_from_Monday_to_Sunday_in_Georgia()
    {
        factory.Clock.SetUtcNow(Tuesday);
        var inside = await PlayerAsync("WeekInside");
        var outside = await PlayerAsync("WeekOutside");
        await EarnAsync(inside, 2, "2026-11-09 00:00");   // the very first minute of the week
        await EarnAsync(inside, 3, "2026-11-15 23:59");   // the very last
        await EarnAsync(outside, 7, "2026-11-08 23:59");  // Sunday before: just outside
        await EarnAsync(outside, 7, "2026-11-16 00:00");  // Monday after: just outside

        var week = await BoardAsync("week");

        Assert.Equal(5, week.Single(r => r.Nickname == "WeekInside").Points);
        Assert.DoesNotContain(week, r => r.Nickname == "WeekOutside");
    }

    [Fact]
    public async Task A_new_week_starts_a_new_board()
    {
        factory.Clock.SetUtcNow(Tuesday);
        var player = await PlayerAsync("Rollover");
        await EarnAsync(player, 4, "2026-11-10 09:00");
        Assert.Contains(await BoardAsync("week"), r => r.Nickname == "Rollover");

        factory.Clock.SetUtcNow(DateTimeOffset.Parse("2026-11-15T20:00:00Z")); // Monday 00:00 in Georgia

        Assert.DoesNotContain(await BoardAsync("week"), r => r.Nickname == "Rollover");
    }

    [Fact]
    public async Task The_week_board_sorts_by_points_then_name_and_hides_players_without_a_nickname()
    {
        factory.Clock.SetUtcNow(Tuesday);
        var b = await PlayerAsync("SortB");
        var a = await PlayerAsync("SortA");
        var top = await PlayerAsync("SortTop");
        var anonymous = await factory.RegisterAsync();
        await EarnAsync(b, 3, "2026-11-10 10:00");
        await EarnAsync(a, 3, "2026-11-10 10:00");
        await EarnAsync(top, 4, "2026-11-10 10:00");
        await EarnAsync(top, 4, "2026-11-11 10:00");
        await EarnAsync(anonymous, 99, "2026-11-10 10:00");

        var names = (await BoardAsync("week")).Select(r => r.Nickname).Where(n => n.StartsWith("Sort")).ToList();

        Assert.Equal(["SortTop", "SortA", "SortB"], names);
        Assert.DoesNotContain(await BoardAsync("week"), r => r.Points == 99);
    }

    [Fact]
    public async Task The_info_endpoint_names_this_weeks_dates_and_has_no_season_when_none_runs()
    {
        factory.Clock.SetUtcNow(Tuesday);
        await ClearSeasonsAsync();

        var info = (await factory.NewClient().GetFromJsonAsync<LeaderboardInfoResponse>("/api/leaderboard/info"))!;

        Assert.Equal("2026-11-10", info.Today);
        Assert.Equal("2026-11-09", info.WeekFrom);
        Assert.Equal("2026-11-15", info.WeekTo);
        Assert.Null(info.Season);
    }

    // ---------- seasons ----------

    private async Task<SeasonDto> CreateSeasonAsync(HttpClient admin, string name, string from, string to, string? prize = null)
    {
        var response = await admin.PostAsJsonAsync("/api/admin/seasons", new SeasonUpsertRequest(name, from, to, prize));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<SeasonDto>())!;
    }

    [Fact]
    public async Task The_season_board_counts_only_the_seasons_dates_and_the_info_shows_the_season()
    {
        factory.Clock.SetUtcNow(Tuesday);
        await ClearSeasonsAsync();
        var admin = await AdminAsync();
        var season = await CreateSeasonAsync(admin, "Autumn", "2026-11-01", "2026-11-30", "A free coffee for the winner");
        var player = await PlayerAsync("SeasonMain");
        var late = await PlayerAsync("SeasonLate");
        await EarnAsync(player, 3, "2026-11-01 00:00");   // first day
        await EarnAsync(player, 2, "2026-11-30 23:59");   // last day
        await EarnAsync(player, 9, "2026-10-31 23:59");   // before
        await EarnAsync(late, 9, "2026-12-01 00:00");     // after

        var board = await BoardAsync("season");
        var info = (await factory.NewClient().GetFromJsonAsync<LeaderboardInfoResponse>("/api/leaderboard/info"))!;

        Assert.Equal(5, board.Single(r => r.Nickname == "SeasonMain").Points);
        Assert.DoesNotContain(board, r => r.Nickname == "SeasonLate");
        Assert.Equal(season.Id, info.Season!.Id);
        Assert.Equal("Autumn", info.Season.Name);
        Assert.Equal("A free coffee for the winner", info.Season.Prize);
        Assert.Equal(21, info.Season.DaysLeft); // 10 Nov .. 30 Nov, both included
    }

    [Fact]
    public async Task No_prize_is_shown_unless_an_admin_wrote_one()
    {
        factory.Clock.SetUtcNow(Tuesday);
        await ClearSeasonsAsync();
        var admin = await AdminAsync();
        await CreateSeasonAsync(admin, "Plain", "2026-11-01", "2026-11-30");

        var info = (await factory.NewClient().GetFromJsonAsync<LeaderboardInfoResponse>("/api/leaderboard/info"))!;

        Assert.Null(info.Season!.Prize);
    }

    [Fact]
    public async Task A_season_that_has_not_started_or_has_ended_is_not_current()
    {
        factory.Clock.SetUtcNow(Tuesday);
        await ClearSeasonsAsync();
        var admin = await AdminAsync();
        await CreateSeasonAsync(admin, "Past", "2026-09-01", "2026-09-30");
        await CreateSeasonAsync(admin, "Future", "2026-12-01", "2026-12-31");

        Assert.Equal(HttpStatusCode.NotFound, (await factory.NewClient().GetAsync("/api/leaderboard?scope=season")).StatusCode);
        Assert.Null((await factory.NewClient().GetFromJsonAsync<LeaderboardInfoResponse>("/api/leaderboard/info"))!.Season);
    }

    [Fact]
    public async Task Admins_can_list_edit_and_delete_seasons()
    {
        factory.Clock.SetUtcNow(Tuesday);
        await ClearSeasonsAsync();
        var admin = await AdminAsync();
        var season = await CreateSeasonAsync(admin, "Draft", "2026-11-01", "2026-11-30");

        var edited = await admin.PutAsJsonAsync($"/api/admin/seasons/{season.Id}", new SeasonUpsertRequest("Final name", "2026-11-02", "2026-11-29", "Prize"));
        Assert.Equal(HttpStatusCode.OK, edited.StatusCode);
        var listed = (await admin.GetFromJsonAsync<List<SeasonDto>>("/api/admin/seasons"))!;
        Assert.Equal("Final name", Assert.Single(listed).Name);

        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync($"/api/admin/seasons/{season.Id}")).StatusCode);
        Assert.Empty((await admin.GetFromJsonAsync<List<SeasonDto>>("/api/admin/seasons"))!);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.DeleteAsync($"/api/admin/seasons/{season.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await admin.PutAsJsonAsync($"/api/admin/seasons/{Guid.NewGuid()}", new SeasonUpsertRequest("x", "2026-11-01", "2026-11-02", null))).StatusCode);
    }

    [Theory]
    [InlineData("", "2026-11-01", "2026-11-30")]            // no name
    [InlineData("Name", "2026-11-30", "2026-11-01")]        // ends before it starts
    [InlineData("Name", "11/01/2026", "2026-11-30")]        // wrong date format
    [InlineData("Name", "2026-01-01", "2027-06-01")]        // longer than a year
    [InlineData("Name", "2026-10-31", "2026-11-05")]        // overlaps "Existing"
    [InlineData("Name", "2026-11-30", "2026-12-15")]        // overlaps on the last day
    public async Task Bad_or_overlapping_seasons_are_refused(string name, string from, string to)
    {
        await ClearSeasonsAsync();
        var admin = await AdminAsync();
        await CreateSeasonAsync(admin, "Existing", "2026-11-01", "2026-11-30");

        var response = await admin.PostAsJsonAsync("/api/admin/seasons", new SeasonUpsertRequest(name, from, to, null));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Single((await admin.GetFromJsonAsync<List<SeasonDto>>("/api/admin/seasons"))!);
    }

    [Fact]
    public async Task Editing_a_season_does_not_clash_with_itself_but_cannot_move_onto_another()
    {
        await ClearSeasonsAsync();
        var admin = await AdminAsync();
        var one = await CreateSeasonAsync(admin, "One", "2026-11-01", "2026-11-30");
        await CreateSeasonAsync(admin, "Two", "2026-12-01", "2026-12-31");

        var same = await admin.PutAsJsonAsync($"/api/admin/seasons/{one.Id}", new SeasonUpsertRequest("One renamed", "2026-11-01", "2026-11-30", null));
        var onto = await admin.PutAsJsonAsync($"/api/admin/seasons/{one.Id}", new SeasonUpsertRequest("One", "2026-11-15", "2026-12-05", null));

        Assert.Equal(HttpStatusCode.OK, same.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, onto.StatusCode);
    }

    [Fact]
    public async Task Only_admins_manage_seasons()
    {
        var player = await factory.RegisterAsync();
        var body = new SeasonUpsertRequest("Sneaky", "2026-11-01", "2026-11-30", null);

        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.NewClient().PostAsJsonAsync("/api/admin/seasons", body)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await player.Client.PostAsJsonAsync("/api/admin/seasons", body)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await player.Client.GetAsync("/api/admin/seasons")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await player.Client.DeleteAsync($"/api/admin/seasons/{Guid.NewGuid()}")).StatusCode);
    }

    [Fact]
    public async Task A_real_approved_quest_lands_on_the_week_board()
    {
        factory.Clock.SetUtcNow(DateTimeOffset.UtcNow); // approvals are stamped with the real clock
        var player = await PlayerAsync("RealQuest");
        var id = (await player.Client.GetMeAsync()).Id;
        await factory.WithDbAsync(async db =>
        {
            db.Completions.Add(new Completion { UserId = id, QuestId = "real-1", Points = 3, CompletedAt = DateTime.UtcNow });
            await db.SaveChangesAsync();
        });

        var row = (await BoardAsync("week")).Single(r => r.Nickname == "RealQuest");

        Assert.Equal(3, row.Points);
    }
}
