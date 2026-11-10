using System.Net.Http.Headers;
using System.Net.Http.Json;
using Lantern.Api.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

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

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureAppConfiguration((_, config) =>
        {
            var settings = new Dictionary<string, string?>
            {
                ["ConnectionStrings:Default"] =
                    $"Server=(localdb)\\MSSQLLocalDB;Database={_database};Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=True",
                ["Database:MigrateOnStartup"] = "true",
                ["Jwt:Key"] = TestJwtKey,
                ["Cors:Origins:0"] = AllowedOrigin,
                ["Cors:Origins:1"] = "http://localhost:3000",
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

    public static string NewEmail() => $"user-{Guid.NewGuid():N}@lantern.test";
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
    List<int> Days,
    bool Onboarded,
    List<string> Unlocked,
    List<string> Completed);

public sealed record LeaderboardRow(string Nickname, string CityId, int Points, int Streak);

public static class ClientExtensions
{
    public static Task<HttpResponseMessage> SetProgressAsync(
        this HttpClient client, int points, string city = "tbilisi", int streak = 1, decimal km = 1m,
        int[]? days = null, string[]? unlocked = null, bool onboarded = true) =>
        client.PutAsJsonAsync("/api/me/progress", new
        {
            cityId = city,
            points,
            streak,
            km,
            days = days ?? [],
            unlocked = unlocked ?? [],
            onboarded,
        });

    public static Task<HttpResponseMessage> SetNicknameAsync(this HttpClient client, string nickname) =>
        client.PutAsJsonAsync("/api/me/nickname", new { nickname });

    public static async Task<MeBody> GetMeAsync(this HttpClient client) =>
        (await client.GetFromJsonAsync<MeBody>("/api/me"))!;
}
