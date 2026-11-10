using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Lantern.Api.Tests;

public class AuthTests(LanternFactory factory) : IClassFixture<LanternFactory>
{
    [Fact]
    public async Task Register_returns_a_token_that_works_immediately()
    {
        var player = await factory.RegisterAsync();

        var me = await player.Client.GetMeAsync();
        Assert.Equal(player.Email, me.Email);
        Assert.Null(me.Nickname);
        Assert.Equal("tbilisi", me.CityId);
        Assert.Equal(0, me.Points);
    }

    [Fact]
    public async Task Register_rejects_a_duplicate_email_ignoring_case()
    {
        var player = await factory.RegisterAsync();

        var response = await factory.NewClient().PostAsJsonAsync(
            "/api/auth/register", new { email = player.Email.ToUpperInvariant(), password = "secret1" });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Theory]
    [InlineData("", "secret1")]
    [InlineData("not-an-email", "secret1")]
    [InlineData("ok@lantern.test", "")]
    [InlineData("ok@lantern.test", "12345")] // shorter than 6
    public async Task Register_rejects_invalid_input(string email, string password)
    {
        var response = await factory.NewClient().PostAsJsonAsync("/api/auth/register", new { email, password });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Login_succeeds_with_the_right_password_and_fails_otherwise()
    {
        var player = await factory.RegisterAsync();
        var client = factory.NewClient();

        var ok = await client.PostAsJsonAsync("/api/auth/login", new { email = player.Email, password = player.Password });
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        Assert.False(string.IsNullOrEmpty((await ok.Content.ReadFromJsonAsync<AuthBody>())!.Token));

        var wrong = await client.PostAsJsonAsync("/api/auth/login", new { email = player.Email, password = "wrong-password" });
        Assert.Equal(HttpStatusCode.Unauthorized, wrong.StatusCode);

        var unknown = await client.PostAsJsonAsync("/api/auth/login", new { email = "nobody@lantern.test", password = "secret1" });
        Assert.Equal(HttpStatusCode.Unauthorized, unknown.StatusCode);
    }

    [Theory]
    [InlineData("{ this is not json")]
    [InlineData("")]
    public async Task A_malformed_request_body_is_a_400_not_a_500(string body)
    {
        var content = new StringContent(body, Encoding.UTF8, "application/json");

        var response = await factory.NewClient().PostAsync("/api/auth/login", content);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Login_email_is_case_insensitive()
    {
        var player = await factory.RegisterAsync();

        var response = await factory.NewClient().PostAsJsonAsync(
            "/api/auth/login", new { email = player.Email.ToUpperInvariant(), password = player.Password });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Five_failed_logins_lock_the_account_for_a_while()
    {
        var player = await factory.RegisterAsync();
        var client = factory.NewClient();

        for (var i = 0; i < 5; i++)
        {
            var failed = await client.PostAsJsonAsync("/api/auth/login", new { email = player.Email, password = "nope" });
            Assert.Equal(HttpStatusCode.Unauthorized, failed.StatusCode);
        }

        // Even the correct password is refused while locked out.
        var locked = await client.PostAsJsonAsync("/api/auth/login", new { email = player.Email, password = player.Password });
        Assert.Equal(HttpStatusCode.TooManyRequests, locked.StatusCode);
    }

    [Fact]
    public async Task Protected_endpoints_answer_401_not_a_redirect()
    {
        var anonymous = factory.NewClient();

        // Exact status codes on purpose: a 302 to a login page must not be mistaken for "unauthorized".
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/me")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.SetSettingsAsync()).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.SetNicknameAsync("Someone")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.PostAsync($"/api/quests/{Guid.NewGuid()}/submit", new MultipartFormDataContent())).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync($"/api/submissions/{Guid.NewGuid()}/photo")).StatusCode);

        var garbage = factory.NewClient("abc.def.ghi");
        Assert.Equal(HttpStatusCode.Unauthorized, (await garbage.GetAsync("/api/me")).StatusCode);
    }

    [Fact]
    public async Task A_token_signed_with_another_key_is_rejected()
    {
        var player = await factory.RegisterAsync();
        var me = await player.Client.GetMeAsync();

        var forged = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = "lantern-api",
            Audience = "lantern-app",
            Subject = new ClaimsIdentity([new Claim(JwtRegisteredClaimNames.Sub, me.Id.ToString())]),
            Expires = DateTime.UtcNow.AddDays(1),
            SigningCredentials = new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes("an-attacker-key-that-is-also-32-bytes-long!")),
                SecurityAlgorithms.HmacSha256),
        });

        var response = await factory.NewClient(forged).GetAsync("/api/me");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task An_expired_token_is_rejected()
    {
        var player = await factory.RegisterAsync();
        var me = await player.Client.GetMeAsync();

        var expired = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = "lantern-api",
            Audience = "lantern-app",
            Subject = new ClaimsIdentity([new Claim(JwtRegisteredClaimNames.Sub, me.Id.ToString())]),
            NotBefore = DateTime.UtcNow.AddDays(-2),
            Expires = DateTime.UtcNow.AddDays(-1),
            SigningCredentials = new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(LanternFactory.TestJwtKey)),
                SecurityAlgorithms.HmacSha256),
        });

        var response = await factory.NewClient(expired).GetAsync("/api/me");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Cors_allows_the_frontend_origin_only()
    {
        var client = factory.NewClient();

        HttpRequestMessage Preflight(string origin) => new(HttpMethod.Options, "/api/me")
        {
            Headers =
            {
                { "Origin", origin },
                { "Access-Control-Request-Method", "GET" },
                { "Access-Control-Request-Headers", "authorization" },
            },
        };

        var allowed = await client.SendAsync(Preflight(LanternFactory.AllowedOrigin));
        Assert.True(allowed.Headers.TryGetValues("Access-Control-Allow-Origin", out var origins));
        Assert.Equal(LanternFactory.AllowedOrigin, Assert.Single(origins!));

        var blocked = await client.SendAsync(Preflight("https://evil.example"));
        Assert.False(blocked.Headers.Contains("Access-Control-Allow-Origin"));
    }
}
