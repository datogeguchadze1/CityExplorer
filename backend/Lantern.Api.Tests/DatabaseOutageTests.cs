using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using Lantern.Api.Data.Entities;
using Lantern.Api.Dtos;
using Lantern.Api.Services;
using Microsoft.EntityFrameworkCore;

namespace Lantern.Api.Tests;

/// <summary>The database cannot be reached at all (a free Supabase project is paused after a week without use).</summary>
public class UnreachableDatabaseFactory : LanternFactory
{
    protected override Dictionary<string, string?> ExtraSettings() => new()
    {
        // Nothing listens on port 1, so every connection fails at once.
        ["ConnectionStrings:Default"] = "Host=127.0.0.1;Port=1;Database=nowhere;Username=x;Password=y;Timeout=2",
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

        Assert.Equal(HttpStatusCode.OK, live.StatusCode);                      // the process is up 
        Assert.Equal(HttpStatusCode.ServiceUnavailable, ready.StatusCode);     // but honest about the database
    }
}

public class CronFactory : SubmissionFactory
{
    public const string Secret = "cron-secret-for-tests";
    protected override Dictionary<string, string?> ExtraSettings() => new(base.ExtraSettings()) { ["CRON_SECRET"] = Secret };
}

/// <summary>The daily clean-up is started by Vercel's scheduler, which sends the secret as a Bearer token.</summary>
public class CronTests(CronFactory factory) : IClassFixture<CronFactory>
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

    private Task<string?> PhotoAsync(Guid submissionId) =>
        factory.WithDbAsync(db => db.Submissions.Where(s => s.Id == submissionId).Select(s => s.PhotoPath).SingleAsync());

    [Fact]
    public async Task The_scheduler_with_the_secret_clears_old_photos()
    {
        var old = await OldSubmissionAsync();

        var response = await factory.NewClient(CronFactory.Secret).GetAsync("/api/cron/retention");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Null(await PhotoAsync(old));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("wrong")]
    public async Task Anyone_else_is_refused_and_nothing_is_cleared(string? secret)
    {
        var old = await OldSubmissionAsync();

        var response = await factory.NewClient(secret).GetAsync("/api/cron/retention");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.NotNull(await PhotoAsync(old));
    }
}

public class CronWithoutSecretTests(LanternFactory factory) : IClassFixture<LanternFactory>
{
    [Fact]
    public async Task Without_a_configured_secret_the_clean_up_cannot_be_started_at_all()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.NewClient("").GetAsync("/api/cron/retention")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.NewClient().GetAsync("/api/cron/retention")).StatusCode);
    }
}
