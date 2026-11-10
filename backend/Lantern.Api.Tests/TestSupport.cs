using System.Net.Http.Headers;
using System.Net.Http.Json;
using Lantern.Api.Data;
using Lantern.Api.Data.Entities;
using Lantern.Api.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Time.Testing;

namespace Lantern.Api.Tests;

/// <summary>
/// Starts the real API against a throwaway LocalDB database (Lantern_Test_&lt;guid&gt;) that is deleted afterwards,
/// so tests never touch the development database.
/// </summary>
public class LanternFactory : WebApplicationFactory<Program>
{
    private readonly string _database = $"Lantern_Test_{Guid.NewGuid():N}";

    public const string AllowedOrigin = "http://localhost:3001";
    public const string TestJwtKey = "test-only-signing-key-that-is-at-least-32-bytes-long";

    /// <summary>Extra configuration for a particular fixture (for example Google credentials).</summary>
    protected virtual Dictionary<string, string?> ExtraSettings() => new();

    /// <summary>Extra services for a particular fixture (for example a fake OpenStreetMap server).</summary>
    protected virtual void ConfigureMoreServices(IServiceCollection services) { }

    /// <summary>
    /// What "now" is for the quest logic only (the Georgian date). Starts at a fixed morning in Tbilisi and can be
    /// advanced by tests. Login tokens keep using the real clock.
    /// </summary>
    public SettableClock Clock { get; } = new(DateTimeOffset.Parse("2026-11-10T08:00:00Z"));

    /// <summary>Errors the API logged while handling requests (otherwise a failure only shows as a bare 500).</summary>
    public ErrorLog ServerErrors { get; } = new();

    /// <summary>
    /// LocalDB on a Windows machine by default. In the build pipeline (Linux, no LocalDB) set LANTERN_TEST_SQL to a connection
    /// string for a SQL Server without a database name, e.g. "Server=localhost,1433;User Id=sa;Password=...;TrustServerCertificate=True".
    /// </summary>
    private static string ConnectionString(string database) =>
        Environment.GetEnvironmentVariable("LANTERN_TEST_SQL") is { Length: > 0 } server
            ? $"{server.TrimEnd(';')};Database={database};MultipleActiveResultSets=True"
            : $"Server=(localdb)\\MSSQLLocalDB;Database={database};Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=True";

    // An empty folder, so tests never depend on a website build that happens to sit in the API's wwwroot.
    private readonly string _emptySite = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), $"lantern-empty-site-{Guid.NewGuid():N}")).FullName;

    /// <summary>The folder the API serves the website from. Empty unless a test provides one.</summary>
    protected virtual string WebRoot => _emptySite;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseWebRoot(WebRoot);
        builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<Microsoft.Extensions.Logging.ILoggerProvider>(new ErrorLogProvider(ServerErrors));
            services.RemoveAll<LeaderboardService>();
            services.AddScoped(sp => new LeaderboardService(sp.GetRequiredService<LanternDbContext>(), Clock));
            services.RemoveAll<QuestService>();
            services.AddScoped(sp => new QuestService(sp.GetRequiredService<LanternDbContext>(), Clock));
            ConfigureMoreServices(services);
        });

        builder.ConfigureAppConfiguration((_, config) =>
        {
            var settings = new Dictionary<string, string?>
            {
                ["ConnectionStrings:Default"] = ConnectionString(_database),
                ["Database:MigrateOnStartup"] = "true",
                ["Jwt:Key"] = TestJwtKey,
                ["Cors:Origins:0"] = AllowedOrigin,
                ["Cors:Origins:1"] = "http://localhost:3000",
                ["Auth:RequireInviteCode"] = "false",
                ["Auth:RequireConfirmedEmail"] = "false", // most tests just want an account; EmailTests turns it on
                ["RateLimit:AuthPerMinute"] = "100000",
                ["Authentication:Google:ClientId"] = "",
                ["Authentication:Google:ClientSecret"] = "",
            };
            foreach (var (key, value) in ExtraSettings()) settings[key] = value;
            config.AddInMemoryCollection(settings);
        });
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            try
            {
                using var scope = Services.CreateScope();
                scope.ServiceProvider.GetRequiredService<LanternDbContext>().Database.EnsureDeleted();
            }
            catch
            {
                // best effort: never fail a test run because cleanup failed
            }
        }
        base.Dispose(disposing);
        if (disposing && Directory.Exists(_emptySite)) Directory.Delete(_emptySite, recursive: true);
    }

    /// <summary>A client that does NOT follow redirects, so a 302 can never be mistaken for a 200 or hidden behind a login page.</summary>
    public HttpClient NewClient(string? token = null)
    {
        var client = CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        if (token is not null) client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    public async Task<TestPlayer> RegisterAsync(string? email = null, string password = "secret1")
    {
        email ??= NewEmail();
        var client = NewClient();
        var response = await client.PostAsJsonAsync("/api/auth/register", new { email, password });
        response.EnsureSuccessStatusCode();
        var body = (await response.Content.ReadFromJsonAsync<AuthBody>())!;
        return new TestPlayer(email, password, body.Token, NewClient(body.Token));
    }

    /// <summary>Runs code against the test database (for setting up places and checking what was stored).</summary>
    public async Task<T> WithDbAsync<T>(Func<LanternDbContext, Task<T>> action)
    {
        using var scope = Services.CreateScope();
        return await action(scope.ServiceProvider.GetRequiredService<LanternDbContext>());
    }

    public Task WithDbAsync(Func<LanternDbContext, Task> action) =>
        WithDbAsync<int>(async db => { await action(db); return 0; });

    /// <summary>Gives a player points the way the server would (directly in the database), for ranking tests.</summary>
    public async Task GivePointsAsync(TestPlayer player, int points, string? city = null)
    {
        var id = (await player.Client.GetMeAsync()).Id;
        await WithDbAsync(async db =>
        {
            var profile = await db.Profiles.SingleAsync(p => p.UserId == id);
            profile.Points = points;
            if (city is not null) profile.CityId = city;
            await db.SaveChangesAsync();
        });
    }

    public static string NewEmail() => $"user-{Guid.NewGuid():N}@lantern.test";
}

public sealed class ErrorLog
{
    private readonly System.Collections.Concurrent.ConcurrentQueue<string> _messages = new();
    public void Add(string message) => _messages.Enqueue(message);
    public override string ToString() => string.Join(" --- ", _messages.Take(3));
}

internal sealed class ErrorLogProvider(ErrorLog log) : Microsoft.Extensions.Logging.ILoggerProvider
{
    public Microsoft.Extensions.Logging.ILogger CreateLogger(string categoryName) => new Sink(log, categoryName);
    public void Dispose() { }

    private sealed class Sink(ErrorLog log, string category) : Microsoft.Extensions.Logging.ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(Microsoft.Extensions.Logging.LogLevel level) => level >= Microsoft.Extensions.Logging.LogLevel.Error;
        public void Log<TState>(Microsoft.Extensions.Logging.LogLevel level, Microsoft.Extensions.Logging.EventId id, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (IsEnabled(level)) log.Add($"{category}: {formatter(state, exception)} {exception}");
        }
    }
}

/// <summary>A clock tests can set to any moment, forwards or backwards (unlike FakeTimeProvider, which only moves forward).</summary>
public sealed class SettableClock(DateTimeOffset start) : TimeProvider
{
    private DateTimeOffset _now = start;
    public void SetUtcNow(DateTimeOffset value) => _now = value;
    public void Advance(TimeSpan by) => _now += by;
    public override DateTimeOffset GetUtcNow() => _now;
}

public sealed record TestPlayer(string Email, string Password, string Token, HttpClient Client);

public sealed record UserBody(Guid Id, string Email);
public sealed record AuthBody(string Token, UserBody User);

public sealed record MeBody(
    Guid Id,
    string Email,
    string? Nickname,
    string CityId,
    int Points,
    int Streak,
    decimal Km,
    bool Onboarded,
    List<string> Completed,
    bool IsAdmin);

public sealed record LeaderboardRow(string Nickname, string CityId, int Points, int Streak);

public static class ClientExtensions
{
    /// <summary>What the app may save about itself: its city and whether the welcome screen is done.</summary>
    public static Task<HttpResponseMessage> SetSettingsAsync(this HttpClient client, string city = "tbilisi", bool onboarded = true) =>
        client.PutAsJsonAsync("/api/me/settings", new { cityId = city, onboarded });

    public static Task<HttpResponseMessage> SetNicknameAsync(this HttpClient client, string nickname) =>
        client.PutAsJsonAsync("/api/me/nickname", new { nickname });

    public static async Task<MeBody> GetMeAsync(this HttpClient client) =>
        (await client.GetFromJsonAsync<MeBody>("/api/me"))!;
}
