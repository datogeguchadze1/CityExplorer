using System.Net;

namespace Lantern.Api.Tests;

/// <summary>Same API, but with Google credentials configured (fake ones: the tests never talk to Google).</summary>
public class GoogleConfiguredFactory : LanternFactory
{
    protected override Dictionary<string, string?> ExtraSettings() => new()
    {
        ["Authentication:Google:ClientId"] = "test-client-id.apps.googleusercontent.com",
        ["Authentication:Google:ClientSecret"] = "test-client-secret",
    };
}

public class GoogleNotConfiguredTests(LanternFactory factory) : IClassFixture<LanternFactory>
{
    [Fact]
    public async Task Start_says_clearly_that_google_is_not_set_up()
    {
        var response = await factory.NewClient().GetAsync("/api/auth/google");

        Assert.Equal(HttpStatusCode.NotImplemented, response.StatusCode);
        Assert.Contains("not set up", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task The_rest_of_the_api_still_works_without_google()
    {
        var response = await factory.NewClient().GetAsync("/api/leaderboard");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}

public class GoogleConfiguredTests(GoogleConfiguredFactory factory) : IClassFixture<GoogleConfiguredFactory>
{
    [Fact]
    public async Task Start_redirects_to_google_for_the_allowed_frontend()
    {
        var response = await factory.NewClient().GetAsync(
            $"/api/auth/google?returnUrl={Uri.EscapeDataString(LanternFactory.AllowedOrigin)}");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var location = response.Headers.Location!.ToString();
        Assert.StartsWith("https://accounts.google.com/", location);
        Assert.Contains("client_id=test-client-id.apps.googleusercontent.com", location);
    }

    [Fact]
    public async Task Start_defaults_to_the_first_allowed_origin()
    {
        var response = await factory.NewClient().GetAsync("/api/auth/google");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
    }

    [Theory]
    [InlineData("https://evil.example")]
    [InlineData("http://localhost:3001.evil.example")]
    [InlineData("javascript:alert(1)")]
    public async Task Start_refuses_return_addresses_that_are_not_allowed(string returnUrl)
    {
        var response = await factory.NewClient().GetAsync($"/api/auth/google?returnUrl={Uri.EscapeDataString(returnUrl)}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode); // never an open redirect
    }

    [Fact]
    public async Task Callback_refuses_return_addresses_that_are_not_allowed()
    {
        var response = await factory.NewClient().GetAsync(
            $"/api/auth/google/callback?returnUrl={Uri.EscapeDataString("https://evil.example")}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Callback_without_a_google_session_sends_the_player_back_with_an_error()
    {
        var response = await factory.NewClient().GetAsync(
            $"/api/auth/google/callback?returnUrl={Uri.EscapeDataString(LanternFactory.AllowedOrigin)}");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal($"{LanternFactory.AllowedOrigin}/login#error=google", response.Headers.Location!.ToString());
    }
}
