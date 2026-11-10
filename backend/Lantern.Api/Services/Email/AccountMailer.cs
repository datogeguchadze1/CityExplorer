using System.Net;
using Lantern.Api.Data.Entities;
using Microsoft.AspNetCore.Identity;

namespace Lantern.Api.Services.Email;

/// <summary>Writes and sends the account emails: confirm your address, reset your password.</summary>
public sealed class AccountMailer(
    UserManager<AppUser> users, IEmailSender sender, IConfiguration config, ILogger<AccountMailer> log)
{
    /// <summary>Where the links point: <c>App:FrontendUrl</c>, or the first allowed web origin.</summary>
    private string FrontendUrl
    {
        get
        {
            var configured = config["App:FrontendUrl"];
            if (!string.IsNullOrWhiteSpace(configured)) return configured.TrimEnd('/');
            return (config.GetSection("Cors:Origins").Get<string[]>()?.FirstOrDefault() ?? "http://localhost:3000").TrimEnd('/');
        }
    }

    private string Link(string path, string email, string token) =>
        $"{FrontendUrl}{path}?email={Uri.EscapeDataString(email)}&token={Uri.EscapeDataString(token)}";

    public Task SendConfirmationAsync(AppUser user) => SendSafelyAsync(user, async () =>
    {
        var token = await users.GenerateEmailConfirmationTokenAsync(user);
        var link = Link("/auth/confirm", user.Email!, token);
        return Build(user.Email!, "Confirm your email for Lantern",
            "Welcome to Lantern! Confirm your email address to start exploring:", link, "Confirm my email",
            "If you did not create a Lantern account you can ignore this message.");
    });

    public Task SendPasswordResetAsync(AppUser user) => SendSafelyAsync(user, async () =>
    {
        var token = await users.GeneratePasswordResetTokenAsync(user);
        var link = Link("/auth/reset", user.Email!, token);
        return Build(user.Email!, "Reset your Lantern password",
            "Someone asked to reset the password of your Lantern account. Choose a new one here (the link works for 24 hours):",
            link, "Choose a new password",
            "If this was not you, ignore this message: your password has not changed.");
    });

    /// <summary>A mail problem must never break sign-up or reveal anything: log it and move on (the player can ask again).</summary>
    private async Task SendSafelyAsync(AppUser user, Func<Task<EmailMessage>> build)
    {
        try
        {
            await sender.SendAsync(await build());
        }
        catch (Exception ex)
        {
            log.LogError(ex, "Could not send an account email to user {UserId}", user.Id);
        }
    }

    private static EmailMessage Build(string to, string subject, string intro, string link, string button, string footer)
    {
        var text = $"{intro}\n\n{link}\n\n{footer}\n\n- Lantern";
        var html = $"""
            <div style="font-family:Arial,sans-serif;max-width:480px;margin:auto;padding:24px;color:#222">
              <h2 style="margin:0 0 12px">Lantern</h2>
              <p>{WebUtility.HtmlEncode(intro)}</p>
              <p><a href="{WebUtility.HtmlEncode(link)}" style="display:inline-block;background:#e8743b;color:#fff;padding:12px 20px;border-radius:10px;text-decoration:none;font-weight:bold">{WebUtility.HtmlEncode(button)}</a></p>
              <p style="color:#666;font-size:13px">{WebUtility.HtmlEncode(footer)}</p>
            </div>
            """;
        return new EmailMessage(to, subject, text, html);
    }
}
