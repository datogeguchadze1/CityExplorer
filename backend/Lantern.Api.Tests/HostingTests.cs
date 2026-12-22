using System.Net;
using System.Net.Http.Json;
using Lantern.Api.Services.Photos;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Lantern.Api.Tests;

/// <summary>The API also serves the website (a folder of static files), so these tests give it a tiny fake one.</summary>
public class WebsiteFactory : LanternFactory
{
    private readonly string _site = Path.Combine(Path.GetTempPath(), $"lantern-site-{Guid.NewGuid():N}");

    protected override string WebRoot => _site;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        Directory.CreateDirectory(Path.Combine(_site, "assets"));
        File.WriteAllText(Path.Combine(_site, "_shell.html"), "<!doctype html><html><body><div id=\"app\">SHELL</div></body></html>");
        File.WriteAllText(Path.Combine(_site, "manifest.webmanifest"), "{ \"name\": \"Lantern\", \"display\": \"standalone\" }");
        File.WriteAllText(Path.Combine(_site, "sw.js"), "self.addEventListener('fetch', () => {});");
        Directory.CreateDirectory(Path.Combine(_site, "icons"));
        File.WriteAllBytes(Path.Combine(_site, "icons", "icon-192.png"), [0x89, 0x50, 0x4E, 0x47]);
        File.WriteAllText(Path.Combine(_site, "favicon.svg"), "<svg xmlns=\"http://www.w3.org/2000/svg\"/>");
        File.WriteAllText(Path.Combine(_site, "assets", "app-abc123.js"), "console.log('hello world, this is a fairly long script body to compress ' + 'x'.repeat(2000));");
        base.ConfigureWebHost(builder);
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing && Directory.Exists(_site)) Directory.Delete(_site, recursive: true);
    }
}

public class WebsiteTests(WebsiteFactory factory) : IClassFixture<WebsiteFactory>
{
    [Fact]
    public async Task The_home_page_and_deep_links_return_the_app_shell_and_are_never_cached()
    {
        foreach (var path in new[] { "/", "/tour/old-tbilisi", "/leaderboard", "/auth/confirm?email=a&token=b" })
        {
            var response = await factory.NewClient().GetAsync(path);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Contains("SHELL", await response.Content.ReadAsStringAsync());
            Assert.Equal("text/html", response.Content.Headers.ContentType!.MediaType);
            Assert.Contains("no-cache", response.Headers.CacheControl!.ToString());
        }
    }

    [Fact]
    public async Task Hashed_asset_files_are_cached_for_a_year_and_other_files_are_not()
    {
        var asset = await factory.NewClient().GetAsync("/assets/app-abc123.js");
        var icon = await factory.NewClient().GetAsync("/favicon.svg");

        Assert.Equal(HttpStatusCode.OK, asset.StatusCode);
        Assert.Contains("immutable", asset.Headers.CacheControl!.ToString());
        Assert.Contains("max-age=31536000", asset.Headers.CacheControl!.ToString());
        Assert.Equal(HttpStatusCode.OK, icon.StatusCode);
        Assert.Contains("no-cache", icon.Headers.CacheControl!.ToString());
    }

    [Fact]
    public async Task The_app_manifest_and_icons_are_served_with_the_right_types()
    {
        var manifest = await factory.NewClient().GetAsync("/manifest.webmanifest");
        var icon = await factory.NewClient().GetAsync("/icons/icon-192.png");

        Assert.Equal(HttpStatusCode.OK, manifest.StatusCode);
        Assert.Equal("application/manifest+json", manifest.Content.Headers.ContentType!.MediaType);
        Assert.Equal(HttpStatusCode.OK, icon.StatusCode);
        Assert.Equal("image/png", icon.Content.Headers.ContentType!.MediaType);
    }

    [Fact]
    public async Task The_service_worker_is_never_cached_so_a_new_version_reaches_phones_quickly()
    {
        var response = await factory.NewClient().GetAsync("/sw.js");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("javascript", response.Content.Headers.ContentType!.MediaType);
        Assert.Contains("no-cache", response.Headers.CacheControl!.ToString());
    }

    [Fact]
    public async Task A_missing_asset_file_is_a_404_not_the_app_shell_in_disguise()
    {
        foreach (var path in new[] { "/assets/nope.js", "/assets/old-hash.css", "/missing.png", "/app.js.map" })
        {
            var response = await factory.NewClient().GetAsync(path);

            // The fallback only answers addresses that look like pages; a missing file must fail loudly.
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
            Assert.DoesNotContain("SHELL", await response.Content.ReadAsStringAsync());
        }
    }

    [Fact]
    public async Task Unknown_api_addresses_are_404_and_real_ones_still_work()
    {
        var client = factory.NewClient();

        var unknown = await client.GetAsync("/api/does-not-exist");
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
        Assert.DoesNotContain("SHELL", await unknown.Content.ReadAsStringAsync());

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/me")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/leaderboard")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/auth/options")).StatusCode);
    }

    [Fact]
    public async Task Only_page_requests_get_the_shell()
    {
        var post = await factory.NewClient().PostAsync("/some-page", null);

        Assert.Equal(HttpStatusCode.NotFound, post.StatusCode);
    }

    [Fact]
    public async Task Script_files_are_compressed_for_browsers_that_accept_it()
    {
        var request = new HttpRequestMessage(HttpMethod.Get, "/assets/app-abc123.js");
        request.Headers.AcceptEncoding.ParseAdd("br, gzip");

        var response = await factory.CreateDefaultClient(new NoDecompressionHandler()).SendAsync(request);

        Assert.True(response.Content.Headers.ContentEncoding.Contains("br") || response.Content.Headers.ContentEncoding.Contains("gzip"));
    }

    [Fact]
    public async Task The_json_api_is_never_compressed()
    {
        var request = new HttpRequestMessage(HttpMethod.Get, "/api/leaderboard");
        request.Headers.AcceptEncoding.ParseAdd("br, gzip");

        var response = await factory.CreateDefaultClient(new NoDecompressionHandler()).SendAsync(request);

        Assert.Empty(response.Content.Headers.ContentEncoding);
    }

    [Fact]
    public async Task Every_response_carries_the_basic_security_headers()
    {
        foreach (var path in new[] { "/", "/api/leaderboard", "/health" })
        {
            var response = await factory.NewClient().GetAsync(path);

            Assert.Equal("nosniff", response.Headers.GetValues("X-Content-Type-Options").Single());
            Assert.Equal("DENY", response.Headers.GetValues("X-Frame-Options").Single());
            Assert.Equal("strict-origin-when-cross-origin", response.Headers.GetValues("Referrer-Policy").Single());
            Assert.Contains("geolocation=(self)", response.Headers.GetValues("Permissions-Policy").Single());
        }
    }

    private sealed class NoDecompressionHandler : DelegatingHandler;
}

public class HealthTests(LanternFactory factory) : IClassFixture<LanternFactory>
{
    [Fact]
    public async Task Health_checks_answer_without_signing_in()
    {
        var live = await factory.NewClient().GetAsync("/health");
        var ready = await factory.NewClient().GetAsync("/health/ready");

        Assert.Equal(HttpStatusCode.OK, live.StatusCode);
        Assert.Equal(HttpStatusCode.OK, ready.StatusCode);
        Assert.Contains("ready", await ready.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task The_android_app_link_names_the_app_and_its_signing_key()
    {
        var response = await factory.NewClient().GetAsync("/.well-known/assetlinks.json");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType!.MediaType);
        using var doc = System.Text.Json.JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var entry = doc.RootElement[0];
        Assert.Equal("delegate_permission/common.handle_all_urls", entry.GetProperty("relation")[0].GetString());
        var target = entry.GetProperty("target");
        Assert.Equal("android_app", target.GetProperty("namespace").GetString());
        Assert.Equal("com.lanternquest.app", target.GetProperty("package_name").GetString());
        Assert.Matches("^([0-9A-F]{2}:){31}[0-9A-F]{2}$", target.GetProperty("sha256_cert_fingerprints")[0].GetString());
    }

    [Fact]
    public async Task Without_a_built_website_the_root_is_simply_not_found()
    {
        // In development the website is served by Vite, not by the API.
        Assert.Equal(HttpStatusCode.NotFound, (await factory.NewClient().GetAsync("/")).StatusCode);
    }

    [Fact]
    public async Task The_keys_for_email_links_are_stored_in_the_database()
    {
        await factory.RegisterAsync();
        // Making any protected token creates a key; ask the API for a password reset link for a known account.
        var player = await factory.RegisterAsync();
        await factory.NewClient().PostAsJsonAsync("/api/auth/forgot-password", new { email = player.Email });

        var keys = await factory.WithDbAsync(db => db.DataProtectionKeys.CountAsync());

        Assert.True(keys >= 1);
    }

    [Fact]
    public void Local_disk_is_the_photo_store_unless_Supabase_is_chosen()
    {
        Assert.IsType<LocalDiskPhotoStore>(factory.Services.GetRequiredService<IPhotoStore>());
    }
}

/// <summary>Behind Vercel's front end the app must see the real client address and know the connection was https.</summary>
public class BehindProxyFactory : LanternFactory
{
    protected override Dictionary<string, string?> ExtraSettings() => new() { ["RateLimit:AuthPerMinute"] = "2" };
}

public class BehindProxyTests(BehindProxyFactory factory) : IClassFixture<BehindProxyFactory>
{
    private static HttpRequestMessage Login(string clientIp, string proto = "https") =>
        new(HttpMethod.Post, "/api/auth/login")
        {
            Content = JsonContent.Create(new { email = "nobody@lantern.test", password = "x" }),
            Headers = { { "X-Forwarded-For", clientIp }, { "X-Forwarded-Proto", proto } },
        };

    [Fact]
    public async Task The_rate_limit_counts_each_real_visitor_separately_not_the_proxy()
    {
        var client = factory.NewClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.SendAsync(Login("203.0.113.1"))).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.SendAsync(Login("203.0.113.1"))).StatusCode);

        Assert.Equal(HttpStatusCode.TooManyRequests, (await client.SendAsync(Login("203.0.113.1"))).StatusCode);   // this visitor is over
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.SendAsync(Login("203.0.113.2"))).StatusCode);      // another visitor is not
    }

    [Fact]
    public async Task The_session_cookie_is_marked_secure_when_the_proxy_says_the_visitor_used_https()
    {
        var player = await factory.RegisterAsync();
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/auth/login")
        {
            Content = JsonContent.Create(new { email = player.Email, password = player.Password }),
            Headers = { { "X-Forwarded-Proto", "https" }, { "X-Forwarded-For", "198.51.100.7" } },
        };

        var response = await factory.NewClient().SendAsync(request);

        var cookie = Assert.Single(response.Headers.GetValues("Set-Cookie"), c => c.StartsWith("lantern.rt="));
        Assert.Contains("secure", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("httponly", cookie, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Without_https_the_cookie_is_not_secure_so_local_development_keeps_working()
    {
        var player = await factory.RegisterAsync();
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/auth/login")
        {
            Content = JsonContent.Create(new { email = player.Email, password = player.Password }),
            Headers = { { "X-Forwarded-For", "198.51.100.8" } },
        };

        var response = await factory.NewClient().SendAsync(request);

        var cookie = Assert.Single(response.Headers.GetValues("Set-Cookie"), c => c.StartsWith("lantern.rt="));
        Assert.DoesNotContain("secure", cookie.Replace("samesite", ""), StringComparison.OrdinalIgnoreCase);
    }
}
