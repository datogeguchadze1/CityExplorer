using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using Lantern.Api.Data.Entities;
using Lantern.Api.Dtos;
using Lantern.Api.Services;
using Microsoft.EntityFrameworkCore;

namespace Lantern.Api.Tests;

/// <summary>The database cannot be reached at all (the free Azure SQL offer pauses it once its monthly allowance is used up).</summary>
public class UnreachableDatabaseFactory : LanternFactory
{
    protected override Dictionary<string, string?> ExtraSettings() => new()
    {
        // Nothing listens on port 1, so every connection fails at once.
        ["ConnectionStrings:Default"] = "Server=tcp:127.0.0.1,1;Database=Nowhere;User Id=x;Password=y;TrustServerCertificate=True;Connect Timeout=2",
    };
}

public class UnreachableDatabaseTests(UnreachableDatabaseFactory factory) : IClassFixture<UnreachableDatabaseFactory>
{
    [Fact]
    public async Task The_app_still_starts_and_says_it_is_not_ready_instead_of_crashing()
    {
        var client = factory.NewClient(); // starting the host runs the start-up migration, which fails here

        var live = await client.GetAsync("/health");
        var ready = await client.GetAsync("/health/ready");

        Assert.Equal(HttpStatusCode.OK, live.StatusCode);                      // the process is up (Azure's health check uses this)
        Assert.Equal(HttpStatusCode.ServiceUnavailable, ready.StatusCode);     // but honest about the database
    }
}

/// <summary>Its own database, so no other test has already used today's clean-up run.</summary>
public class RetentionTriggerFactory : SubmissionFactory;

public class RetentionTriggerTests(RetentionTriggerFactory factory) : IClassFixture<RetentionTriggerFactory>
{
    /// <summary>An approved submission from long ago with a stored photo, written straight to the database (no API call).</summary>
    private async Task<Guid> OldSubmissionAsync()
    {
        var submissionId = Guid.NewGuid();
        await factory.WithDbAsync(async db =>
        {
            var user = new AppUser { Id = Guid.NewGuid(), UserName = LanternFactory.NewEmail(), Email = $"{Guid.NewGuid():N}@lantern.test" };
            db.Users.Add(user);
            var place = new Place { Source = PlaceSource.Curated, TitleEn = "Old", TitleKa = "Old", Lat = -40, Lng = -60, IsActive = true };
            db.Places.Add(place);
            var quest = new DailyQuest { UserId = user.Id, PlaceId = place.Id, LocalDate = new DateOnly(2026, 7, 1), Difficulty = QuestDifficulty.Easy, Points = 1, Status = QuestStatus.Completed };
            db.DailyQuests.Add(quest);
            var key = await factory.Store.SaveAsync(user.Id, submissionId, "photo", [1, 2, 3]);
            db.Submissions.Add(new Submission
            {
                Id = submissionId, UserId = user.Id, DailyQuestId = quest.Id, Status = SubmissionStatus.Approved,
                PhotoPath = key, Lat = -40, Lng = -60, CreatedAt = DateTime.UtcNow.AddDays(-120),
            });
            await db.SaveChangesAsync();
        });
        return submissionId;
    }

    private async Task<string?> PhotoAfterAsync(Guid submissionId, int checks)
    {
        string? photo = "not yet";
        for (var i = 0; i < checks && photo is not null; i++)
        {
            await Task.Delay(250);
            photo = await factory.WithDbAsync(db => db.Submissions.Where(s => s.Id == submissionId).Select(s => s.PhotoPath).SingleAsync());
        }
        return photo;
    }

    [Fact]
    public async Task The_daily_clean_up_runs_when_players_use_the_app_and_only_once_a_day()
    {
        var first = await OldSubmissionAsync();
        Assert.NotNull(await PhotoAfterAsync(first, 4)); // nobody used the app yet: nothing runs on its own

        await factory.NewClient().GetAsync("/api/leaderboard"); // a player shows up: the database is awake anyway
        Assert.Null(await PhotoAfterAsync(first, 40));

        var second = await OldSubmissionAsync();
        await factory.NewClient().GetAsync("/api/leaderboard");
        Assert.NotNull(await PhotoAfterAsync(second, 6)); // already ran today: it waits for tomorrow
    }
}
