using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using Lantern.Api.Services.Email;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Lantern.Api.Tests;

public sealed class CapturingEmailSender : IEmailSender
{
    public ConcurrentQueue<EmailMessage> Sent { get; } = new();

    public Task SendAsync(EmailMessage message, CancellationToken ct = default)
    {
        Sent.Enqueue(message);
        return Task.CompletedTask;
    }

    public List<EmailMessage> To(string email) =>
        Sent.Where(m => string.Equals(m.To, email, StringComparison.OrdinalIgnoreCase)).ToList();
}

/// <summary>Sign-up needs a confirmed email, and the emails are captured instead of sent.</summary>
public class EmailFactory : LanternFactory
{
    public CapturingEmailSender Mail { get; } = new();

    protected override Dictionary<string, string?> ExtraSettings() => new()
    {
        ["Auth:RequireConfirmedEmail"] = "true",
        ["App:FrontendUrl"] = "https://app.lantern.test",
    };

    protected override void ConfigureMoreServices(IServiceCollection services)
    {
        services.RemoveAll<IEmailSender>();
        services.AddSingleton<IEmailSender>(Mail);
    }
}

public class EmailTests(EmailFactory factory) : IClassFixture<EmailFactory>
{
    private sealed record Link(string Email, string Token, string Path);

    private static Link LinkIn(EmailMessage message)
    {
        var match = Regex.Match(message.Text, @"https://app\.lantern\.test(/auth/\w+)\?email=([^&\s]+)&token=([^\s]+)");
        Assert.True(match.Success, "no link in: " + message.Text);
        return new Link(Uri.UnescapeDataString(match.Groups[2].Value), Uri.UnescapeDataString(match.Groups[3].Value), match.Groups[1].Value);
    }

    private async Task<(string Email, string Password)> SignUpAsync()
    {
        var email = LanternFactory.NewEmail();
        var response = await factory.NewClient().PostAsJsonAsync("/api/auth/register", new { email, password = "secret1" });
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        return (email, "secret1");
    }

    private Task<HttpResponseMessage> LoginAsync(string email, string password) =>
        factory.NewClient().PostAsJsonAsync("/api/auth/login", new { email, password });

    private Task<HttpResponseMessage> ConfirmAsync(Link link) =>
        factory.NewClient().PostAsJsonAsync("/api/auth/confirm-email", new { email = link.Email, token = link.Token });

    // ---------- confirming ----------

    [Fact]
    public async Task Signing_up_sends_a_confirmation_link_and_no_token()
    {
        var email = LanternFactory.NewEmail();

        var response = await factory.NewClient().PostAsJsonAsync("/api/auth/register", new { email, password = "secret1" });

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("\"confirmationRequired\":true", body);
        Assert.DoesNotContain("token", body, StringComparison.OrdinalIgnoreCase);

        var mail = Assert.Single(factory.Mail.To(email));
        Assert.Contains("Confirm", mail.Subject);
        Assert.Equal("/auth/confirm", LinkIn(mail).Path);
        Assert.Contains("href=", mail.Html);
    }

    [Fact]
    public async Task Login_is_blocked_until_the_email_is_confirmed_but_only_for_the_right_password()
    {
        var (email, password) = await SignUpAsync();

        var blocked = await LoginAsync(email, password);
        Assert.Equal(HttpStatusCode.Forbidden, blocked.StatusCode);
        Assert.Contains("email_not_confirmed", await blocked.Content.ReadAsStringAsync());

        // A wrong password still looks like any other wrong password: nothing reveals the account exists.
        Assert.Equal(HttpStatusCode.Unauthorized, (await LoginAsync(email, "wrong-password")).StatusCode);
    }

    [Fact]
    public async Task The_link_confirms_the_address_and_signs_the_player_in()
    {
        var (email, password) = await SignUpAsync();
        var link = LinkIn(Assert.Single(factory.Mail.To(email)));

        var confirmed = await ConfirmAsync(link);

        Assert.Equal(HttpStatusCode.OK, confirmed.StatusCode);
        var auth = (await confirmed.Content.ReadFromJsonAsync<AuthBody>())!;
        Assert.Equal(email, (await factory.NewClient(auth.Token).GetMeAsync()).Email);
        Assert.Equal(HttpStatusCode.OK, (await LoginAsync(email, password)).StatusCode);
    }

    [Fact]
    public async Task A_wrong_or_foreign_token_does_not_confirm()
    {
        var (email, _) = await SignUpAsync();
        var (otherEmail, _) = await SignUpAsync();
        var mine = LinkIn(Assert.Single(factory.Mail.To(email)));

        Assert.Equal(HttpStatusCode.BadRequest, (await ConfirmAsync(mine with { Token = "not-a-real-token" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await ConfirmAsync(mine with { Email = otherEmail })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await ConfirmAsync(mine with { Email = "nobody@lantern.test" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await ConfirmAsync(mine with { Token = "" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await LoginAsync(email, "secret1")).StatusCode); // still unconfirmed
    }

    [Fact]
    public async Task Resending_sends_a_fresh_link_for_unconfirmed_accounts_only_and_always_answers_204()
    {
        var (email, _) = await SignUpAsync();
        var client = factory.NewClient();

        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsJsonAsync("/api/auth/resend-confirmation", new { email })).StatusCode);
        Assert.Equal(2, factory.Mail.To(email).Count);

        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsJsonAsync("/api/auth/resend-confirmation", new { email = "ghost@lantern.test" })).StatusCode);
        Assert.Empty(factory.Mail.To("ghost@lantern.test"));

        await ConfirmAsync(LinkIn(factory.Mail.To(email).Last()));
        await client.PostAsJsonAsync("/api/auth/resend-confirmation", new { email });
        Assert.Equal(2, factory.Mail.To(email).Count); // already confirmed: nothing more is sent
    }

    // ---------- forgotten password ----------

    private async Task<(string Email, Link Reset)> ForgotAsync()
    {
        var (email, _) = await SignUpAsync();
        await ConfirmAsync(LinkIn(Assert.Single(factory.Mail.To(email))));
        var before = factory.Mail.To(email).Count;
        Assert.Equal(HttpStatusCode.NoContent, (await factory.NewClient().PostAsJsonAsync("/api/auth/forgot-password", new { email })).StatusCode);
        var mails = factory.Mail.To(email);
        Assert.Equal(before + 1, mails.Count);
        var reset = LinkIn(mails.Last());
        Assert.Equal("/auth/reset", reset.Path);
        return (email, reset);
    }

    [Fact]
    public async Task Forgot_password_answers_204_for_unknown_addresses_without_sending_anything()
    {
        var response = await factory.NewClient().PostAsJsonAsync("/api/auth/forgot-password", new { email = "ghost2@lantern.test" });

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Empty(factory.Mail.To("ghost2@lantern.test"));
    }

    [Fact]
    public async Task The_reset_link_sets_a_new_password_and_works_once()
    {
        var (email, reset) = await ForgotAsync();
        var client = factory.NewClient();

        var done = await client.PostAsJsonAsync("/api/auth/reset-password", new { email, token = reset.Token, newPassword = "brand-new-1" });

        Assert.Equal(HttpStatusCode.NoContent, done.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await LoginAsync(email, "brand-new-1")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await LoginAsync(email, "secret1")).StatusCode);

        var again = await client.PostAsJsonAsync("/api/auth/reset-password", new { email, token = reset.Token, newPassword = "another-one-2" });
        Assert.Equal(HttpStatusCode.BadRequest, again.StatusCode); // links are single use
    }

    [Fact]
    public async Task Resetting_the_password_signs_out_every_device()
    {
        var (email, reset) = await ForgotAsync();
        var device = factory.NewClient(); // keeps its session cookie like a browser
        Assert.Equal(HttpStatusCode.OK, (await device.PostAsJsonAsync("/api/auth/login", new { email, password = "secret1" })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await device.PostAsync("/api/auth/refresh", null)).StatusCode);

        await factory.NewClient().PostAsJsonAsync("/api/auth/reset-password", new { email, token = reset.Token, newPassword = "brand-new-1" });

        Assert.Equal(HttpStatusCode.Unauthorized, (await device.PostAsync("/api/auth/refresh", null)).StatusCode);
    }

    [Fact]
    public async Task A_bad_token_or_a_too_short_password_is_refused_and_changes_nothing()
    {
        var (email, reset) = await ForgotAsync();
        var client = factory.NewClient();

        var badToken = await client.PostAsJsonAsync("/api/auth/reset-password", new { email, token = "nope", newPassword = "brand-new-1" });
        var weak = await client.PostAsJsonAsync("/api/auth/reset-password", new { email, token = reset.Token, newPassword = "123" });
        var missing = await client.PostAsJsonAsync("/api/auth/reset-password", new { email, token = reset.Token, newPassword = "" });

        Assert.Equal(HttpStatusCode.BadRequest, badToken.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, weak.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, missing.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await LoginAsync(email, "secret1")).StatusCode); // old password still works
    }

    [Fact]
    public async Task Resetting_also_ends_a_lockout_and_confirms_an_address_that_was_never_confirmed()
    {
        var (email, _) = await SignUpAsync(); // never confirmed
        for (var i = 0; i < 5; i++) await LoginAsync(email, "wrong");
        Assert.Equal(HttpStatusCode.TooManyRequests, (await LoginAsync(email, "secret1")).StatusCode); // locked out
        await factory.NewClient().PostAsJsonAsync("/api/auth/forgot-password", new { email });
        var reset = LinkIn(factory.Mail.To(email).Last());

        var done = await factory.NewClient().PostAsJsonAsync("/api/auth/reset-password", new { email, token = reset.Token, newPassword = "fresh-pass-3" });

        Assert.Equal(HttpStatusCode.NoContent, done.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await LoginAsync(email, "fresh-pass-3")).StatusCode);
    }

    [Fact]
    public async Task Email_text_does_not_carry_the_password()
    {
        var email = LanternFactory.NewEmail();
        await factory.NewClient().PostAsJsonAsync("/api/auth/register", new { email, password = "very-secret-pw" });

        var mail = Assert.Single(factory.Mail.To(email));

        Assert.DoesNotContain("very-secret-pw", mail.Text + mail.Html);
    }
}

/// <summary>A sender that fails must not break sign-up.</summary>
public class FailingMailFactory : LanternFactory
{
    protected override Dictionary<string, string?> ExtraSettings() => new() { ["Auth:RequireConfirmedEmail"] = "true" };

    protected override void ConfigureMoreServices(IServiceCollection services)
    {
        services.RemoveAll<IEmailSender>();
        services.AddSingleton<IEmailSender>(new ThrowingSender());
    }

    private sealed class ThrowingSender : IEmailSender
    {
        public Task SendAsync(EmailMessage message, CancellationToken ct = default) => throw new IOException("SMTP is down");
    }
}

public class MailOutageTests(FailingMailFactory factory) : IClassFixture<FailingMailFactory>
{
    [Fact]
    public async Task Sign_up_still_works_when_the_mail_server_is_down()
    {
        var response = await factory.NewClient().PostAsJsonAsync("/api/auth/register", new { email = LanternFactory.NewEmail(), password = "secret1" });

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
    }
}

/// <summary>Sign-up, sign-in and the email links are limited per client address.</summary>
public class AuthRateLimitFactory : LanternFactory
{
    protected override Dictionary<string, string?> ExtraSettings() => new() { ["RateLimit:AuthPerMinute"] = "3" };
}

public class AuthRateLimitTests(AuthRateLimitFactory factory) : IClassFixture<AuthRateLimitFactory>
{
    [Fact]
    public async Task Too_many_login_attempts_in_a_minute_get_429()
    {
        var client = factory.NewClient();
        for (var i = 0; i < 3; i++)
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync("/api/auth/login", new { email = "x@lantern.test", password = "nope" })).StatusCode);

        var blocked = await client.PostAsJsonAsync("/api/auth/login", new { email = "x@lantern.test", password = "nope" });

        Assert.Equal(HttpStatusCode.TooManyRequests, blocked.StatusCode);
    }
}

/// <summary>No App:FrontendUrl set (the default): links point at the first allowed web origin.</summary>
public class DefaultLinkFactory : LanternFactory
{
    public CapturingEmailSender Mail { get; } = new();
    protected override Dictionary<string, string?> ExtraSettings() => new() { ["Auth:RequireConfirmedEmail"] = "true", ["App:FrontendUrl"] = "" };

    protected override void ConfigureMoreServices(IServiceCollection services)
    {
        services.RemoveAll<IEmailSender>();
        services.AddSingleton<IEmailSender>(Mail);
    }
}

public class DefaultLinkTests(DefaultLinkFactory factory) : IClassFixture<DefaultLinkFactory>
{
    [Fact]
    public async Task Links_use_the_first_allowed_web_origin_when_no_frontend_url_is_set()
    {
        var email = LanternFactory.NewEmail();
        await factory.NewClient().PostAsJsonAsync("/api/auth/register", new { email, password = "secret1" });

        var mail = Assert.Single(factory.Mail.To(email));

        Assert.Contains(LanternFactory.AllowedOrigin + "/auth/confirm?email=", mail.Text);
    }
}
