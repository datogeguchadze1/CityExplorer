using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Lantern.Api.Auth;
using Lantern.Api.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.JsonWebTokens;

namespace Lantern.Api.Tests;

public class RefreshTests(LanternFactory factory) : IClassFixture<LanternFactory>
{
    private static string CookieHeader(HttpResponseMessage response) =>
        Assert.Single(response.Headers.GetValues("Set-Cookie"), c => c.StartsWith(RefreshService.CookieName + "="));

    private static string CookieValue(string setCookie) => setCookie.Split(';')[0][(RefreshService.CookieName.Length + 1)..];

    /// <summary>A second browser that was handed the same session cookie (another tab, or a thief).</summary>
    private HttpClient WithCookie(string value)
    {
        var client = factory.NewClient();
        client.DefaultRequestHeaders.Add("Cookie", $"{RefreshService.CookieName}={value}");
        return client;
    }

    private async Task<(string Email, HttpClient Browser, string Cookie)> SignedInBrowserAsync()
    {
        var email = LanternFactory.NewEmail();
        var browser = factory.NewClient();
        var response = await browser.PostAsJsonAsync("/api/auth/register", new { email, password = "secret1" });
        response.EnsureSuccessStatusCode();
        return (email, browser, CookieValue(CookieHeader(response)));
    }

    [Fact]
    public async Task Signing_in_sets_an_httpOnly_session_cookie_limited_to_the_auth_endpoints()
    {
        var email = LanternFactory.NewEmail();
        var response = await factory.NewClient().PostAsJsonAsync("/api/auth/register", new { email, password = "secret1" });

        var cookie = CookieHeader(response);

        Assert.Contains("httponly", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=lax", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("path=/api/auth", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("expires=", cookie, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task The_access_token_is_short_lived()
    {
        var player = await factory.RegisterAsync();

        var jwt = new JsonWebTokenHandler().ReadJsonWebToken(player.Token);

        Assert.InRange(jwt.ValidTo - DateTime.UtcNow, TimeSpan.FromMinutes(10), TimeSpan.FromMinutes(16));
    }

    [Fact]
    public async Task Only_a_hash_of_the_session_token_is_stored()
    {
        var (_, _, cookie) = await SignedInBrowserAsync();

        var stored = await factory.WithDbAsync(db => db.RefreshTokens.Select(t => t.TokenHash).ToListAsync());

        Assert.DoesNotContain(cookie, stored);
        Assert.Contains(RefreshService.Hash(cookie), stored);
    }

    [Fact]
    public async Task The_cookie_buys_a_new_access_token_and_is_swapped_for_a_new_cookie()
    {
        var (email, browser, cookie) = await SignedInBrowserAsync();

        var response = await browser.PostAsync("/api/auth/refresh", null); // the browser sends its cookie by itself

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var auth = (await response.Content.ReadFromJsonAsync<AuthBody>())!;
        Assert.Equal(email, (await factory.NewClient(auth.Token).GetMeAsync()).Email);
        Assert.NotEqual(cookie, CookieValue(CookieHeader(response))); // rotated
    }

    [Fact]
    public async Task Without_a_valid_cookie_there_is_no_session()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.NewClient().PostAsync("/api/auth/refresh", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await WithCookie("not-a-real-token").PostAsync("/api/auth/refresh", null)).StatusCode);
    }

    [Fact]
    public async Task A_token_used_a_second_time_right_away_is_treated_as_another_tab_and_still_works()
    {
        var (_, browser, cookie) = await SignedInBrowserAsync();
        await browser.PostAsync("/api/auth/refresh", null);

        var otherTab = await WithCookie(cookie).PostAsync("/api/auth/refresh", null);

        Assert.Equal(HttpStatusCode.OK, otherTab.StatusCode);
    }

    [Fact]
    public async Task Replaying_an_old_token_later_ends_every_session_of_that_player()
    {
        var (_, browser, cookie) = await SignedInBrowserAsync();
        var rotated = await browser.PostAsync("/api/auth/refresh", null);
        var newest = CookieValue(CookieHeader(rotated));
        // Pretend the first rotation happened a while ago, outside the grace window.
        await factory.WithDbAsync(async db =>
        {
            var hash = RefreshService.Hash(cookie);
            await db.RefreshTokens.Where(t => t.TokenHash == hash)
                .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAt, DateTime.UtcNow.AddMinutes(-5)));
        });

        var replay = await WithCookie(cookie).PostAsync("/api/auth/refresh", null);

        Assert.Equal(HttpStatusCode.Unauthorized, replay.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await WithCookie(newest).PostAsync("/api/auth/refresh", null)).StatusCode); // the thief's victim is signed out too
    }

    [Fact]
    public async Task Expired_sessions_do_not_refresh()
    {
        var (_, _, cookie) = await SignedInBrowserAsync();
        await factory.WithDbAsync(async db =>
        {
            var hash = RefreshService.Hash(cookie);
            await db.RefreshTokens.Where(t => t.TokenHash == hash)
                .ExecuteUpdateAsync(s => s.SetProperty(t => t.ExpiresAt, DateTime.UtcNow.AddMinutes(-1)));
        });

        Assert.Equal(HttpStatusCode.Unauthorized, (await WithCookie(cookie).PostAsync("/api/auth/refresh", null)).StatusCode);
    }

    [Fact]
    public async Task Signing_out_ends_the_session_and_removes_the_cookie()
    {
        var (_, browser, cookie) = await SignedInBrowserAsync();

        var logout = await browser.PostAsync("/api/auth/logout", null);

        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
        Assert.Contains("expires=Thu, 01 Jan 1970", CookieHeader(logout), StringComparison.OrdinalIgnoreCase);
        Assert.Equal(HttpStatusCode.Unauthorized, (await WithCookie(cookie).PostAsync("/api/auth/refresh", null)).StatusCode);
    }

    [Fact]
    public async Task Only_our_own_web_origins_may_use_the_cookie()
    {
        var (_, browser, _) = await SignedInBrowserAsync();

        HttpRequestMessage From(string origin) => new(HttpMethod.Post, "/api/auth/refresh") { Headers = { { "Origin", origin } } };

        Assert.Equal(HttpStatusCode.Forbidden, (await browser.SendAsync(From("https://evil.example"))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await browser.SendAsync(From(LanternFactory.AllowedOrigin))).StatusCode);

        var logout = new HttpRequestMessage(HttpMethod.Post, "/api/auth/logout") { Headers = { { "Origin", "https://evil.example" } } };
        Assert.Equal(HttpStatusCode.Forbidden, (await browser.SendAsync(logout)).StatusCode);
    }

    [Fact]
    public async Task The_servers_own_address_is_always_an_allowed_origin()
    {
        // In production the website is served from the API's own address, so no CORS setting is needed for it to work.
        var (_, browser, _) = await SignedInBrowserAsync();
        var own = new HttpRequestMessage(HttpMethod.Post, "/api/auth/refresh") { Headers = { { "Origin", "http://localhost" } } };

        Assert.Equal(HttpStatusCode.OK, (await browser.SendAsync(own)).StatusCode);
    }

    [Fact]
    public async Task Cors_lets_the_app_send_its_cookie()
    {
        var request = new HttpRequestMessage(HttpMethod.Options, "/api/auth/refresh")
        {
            Headers = { { "Origin", LanternFactory.AllowedOrigin }, { "Access-Control-Request-Method", "POST" } },
        };

        var response = await factory.NewClient().SendAsync(request);

        Assert.Equal("true", Assert.Single(response.Headers.GetValues("Access-Control-Allow-Credentials")));
        Assert.Equal(LanternFactory.AllowedOrigin, Assert.Single(response.Headers.GetValues("Access-Control-Allow-Origin")));
    }

    [Fact]
    public async Task Each_sign_in_is_its_own_session_so_signing_out_one_device_keeps_the_other()
    {
        var email = LanternFactory.NewEmail();
        await factory.NewClient().PostAsJsonAsync("/api/auth/register", new { email, password = "secret1" });
        var phone = factory.NewClient();
        var laptop = factory.NewClient();
        await phone.PostAsJsonAsync("/api/auth/login", new { email, password = "secret1" });
        await laptop.PostAsJsonAsync("/api/auth/login", new { email, password = "secret1" });

        await phone.PostAsync("/api/auth/logout", null);

        Assert.Equal(HttpStatusCode.Unauthorized, (await phone.PostAsync("/api/auth/refresh", null)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await laptop.PostAsync("/api/auth/refresh", null)).StatusCode);
    }
}
