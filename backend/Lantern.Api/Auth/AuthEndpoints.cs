using System.Net.Mail;
using System.Security.Claims;
using Lantern.Api.Data;
using Lantern.Api.Data.Entities;
using Lantern.Api.Dtos;
using Lantern.Api.Services;
using Lantern.Api.Services.Email;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;

namespace Lantern.Api.Auth;

public static class AuthEndpoints
{
    /// <summary>Cookie scheme used only for the few seconds of the Google sign-in handshake.</summary>
    public const string ExternalScheme = "External";
    public const string GoogleScheme = "Google";
    public const string AuthRateLimitPolicy = "auth";

    /// <summary>On by default. Development turns it off until email sending is set up.</summary>
    private static bool RequireConfirmedEmail(IConfiguration config) => config.GetValue("Auth:RequireConfirmedEmail", true);

    /// <summary>On by default: while the beta is closed, a new account needs an invite code. Development turns it off.</summary>
    private static bool RequireInvite(IConfiguration config) => config.GetValue("Auth:RequireInviteCode", true);

    private static IResult Options(IConfiguration config) => Results.Ok(new AuthOptionsResponse(RequireInvite(config)));

    private static IResult InviteInvalid() =>
        Results.Problem(
            statusCode: 400,
            title: "Lantern is invite-only for now. Enter a valid invite code.",
            extensions: new Dictionary<string, object?> { ["code"] = "invite_invalid" });

    public static void MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/auth").WithTags("Auth");
        group.MapGet("/options", Options);
        group.MapPost("/refresh", Refresh).RequireRateLimiting(AuthRateLimitPolicy);
        group.MapPost("/logout", Logout);
        group.MapPost("/register", Register).RequireRateLimiting(AuthRateLimitPolicy);
        group.MapPost("/login", Login).RequireRateLimiting(AuthRateLimitPolicy);
        group.MapPost("/confirm-email", ConfirmEmail).RequireRateLimiting(AuthRateLimitPolicy);
        group.MapPost("/resend-confirmation", ResendConfirmation).RequireRateLimiting(AuthRateLimitPolicy);
        group.MapPost("/forgot-password", ForgotPassword).RequireRateLimiting(AuthRateLimitPolicy);
        group.MapPost("/reset-password", ResetPassword).RequireRateLimiting(AuthRateLimitPolicy);
        group.MapGet("/google", GoogleStart);
        group.MapGet("/google/callback", GoogleCallback);
    }

    /// <summary>Starts a session (sets the refresh cookie) and returns the short-lived access token.</summary>
    private static async Task<AuthResponse> ToAuthResponseAsync(
        AppUser user, JwtTokenService tokens, RoleService roles, RefreshService refresh, HttpContext http)
    {
        await refresh.IssueAsync(user, http);
        return new(tokens.CreateToken(user, await roles.GetRolesAsync(user)), new UserDto(user.Id, user.Email ?? ""));
    }

    /// <summary>
    /// The browser app has no token after a reload (it is never kept in storage); its httpOnly cookie buys a new one here.
    /// Only the configured web origins may call this, so another site cannot make a visitor's browser do it.
    /// </summary>
    private static async Task<IResult> Refresh(
        HttpContext http, IConfiguration config, RefreshService refresh, JwtTokenService tokens, RoleService roles)
    {
        if (!OriginAllowed(http, config)) return Results.Problem(statusCode: 403, title: "That origin is not allowed.");
        var user = await refresh.RotateAsync(http);
        if (user is null) return Results.Problem(statusCode: 401, title: "Please sign in.");
        return Results.Ok(new AuthResponse(tokens.CreateToken(user, await roles.GetRolesAsync(user)), new UserDto(user.Id, user.Email ?? "")));
    }

    private static async Task<IResult> Logout(HttpContext http, IConfiguration config, RefreshService refresh)
    {
        if (!OriginAllowed(http, config)) return Results.Problem(statusCode: 403, title: "That origin is not allowed.");
        await refresh.RevokeCurrentAsync(http);
        return Results.NoContent();
    }

    /// <summary>A browser always says where a cross-site request comes from; refuse any origin we do not serve.</summary>
    private static bool OriginAllowed(HttpContext http, IConfiguration config)
    {
        var origin = http.Request.Headers.Origin.ToString();
        return string.IsNullOrEmpty(origin) || AllowedOrigins(http, config).Contains(origin.TrimEnd('/'), StringComparer.OrdinalIgnoreCase);
    }

    private static async Task<IResult> Register(
        RegisterRequest request,
        UserManager<AppUser> users,
        LanternDbContext db,
        JwtTokenService tokens,
        RoleService roles,
        AccountMailer mailer,
        InviteService invites,
        IConfiguration config,
        RefreshService refresh,
        HttpContext http)
    {
        var email = request.Email?.Trim();
        if (string.IsNullOrEmpty(email) || !MailAddress.TryCreate(email, out _))
            return Results.Problem(statusCode: 400, title: "Enter a valid email address.");
        if (string.IsNullOrEmpty(request.Password))
            return Results.Problem(statusCode: 400, title: "Enter a password.");

        // The owner's own address (Admin:Email) needs no invite: otherwise nobody could create the first account that makes invites.
        var needsInvite = RequireInvite(config) && !string.Equals(email, config["Admin:Email"], StringComparison.OrdinalIgnoreCase);
        if (needsInvite && InviteService.Normalize(request.InviteCode) is null) return InviteInvalid();
        // Spend the code first (atomically); it is given back below if the account cannot be created.
        if (needsInvite && !await invites.TryRedeemAsync(request.InviteCode)) return InviteInvalid();

        var user = new AppUser { Id = Guid.NewGuid(), UserName = email, Email = email };
        var result = await users.CreateAsync(user, request.Password);
        if (!result.Succeeded)
        {
            if (needsInvite) await invites.ReleaseAsync(request.InviteCode);
            if (result.Errors.Any(e => e.Code is "DuplicateUserName" or "DuplicateEmail"))
                return Results.Problem(statusCode: 409, title: "An account with this email already exists.");
            return Results.Problem(
                statusCode: 400,
                title: "Registration failed.",
                detail: string.Join(" ", result.Errors.Select(e => e.Description)));
        }

        await db.GetOrCreateProfileAsync(user.Id);

        if (RequireConfirmedEmail(config))
        {
            await mailer.SendConfirmationAsync(user);
            return Results.Accepted(value: new ConfirmationRequiredResponse(true, email));
        }

        return Results.Ok(await ToAuthResponseAsync(user, tokens, roles, refresh, http));
    }

    private static async Task<IResult> Login(
        LoginRequest request,
        UserManager<AppUser> users,
        JwtTokenService tokens,
        RoleService roles,
        IConfiguration config,
        RefreshService refresh,
        HttpContext http)
    {
        // Same answer for "no such user" and "wrong password" so the API does not reveal which emails exist.
        var invalid = Results.Problem(statusCode: 401, title: "Wrong email or password.");

        var email = request.Email?.Trim();
        if (string.IsNullOrEmpty(email) || string.IsNullOrEmpty(request.Password)) return invalid;

        var user = await users.FindByEmailAsync(email);
        if (user is null) return invalid;

        if (await users.IsLockedOutAsync(user))
            return Results.Problem(statusCode: 429, title: "Too many failed attempts. Try again in a few minutes.");

        if (!await users.CheckPasswordAsync(user, request.Password))
        {
            await users.AccessFailedAsync(user);
            return invalid;
        }

        await users.ResetAccessFailedCountAsync(user);

        // Only said after the password is right, so it does not reveal which emails have accounts.
        if (RequireConfirmedEmail(config) && !user.EmailConfirmed)
            return Results.Problem(
                statusCode: 403,
                title: "Please confirm your email first. We sent you a link.",
                extensions: new Dictionary<string, object?> { ["code"] = "email_not_confirmed" });

        return Results.Ok(await ToAuthResponseAsync(user, tokens, roles, refresh, http));
    }

    private static IResult InvalidLink() =>
        Results.Problem(statusCode: 400, title: "This link is invalid or has expired. Ask for a new one.");

    /// <summary>The link in the confirmation email lands here (via the web app). Confirming also signs the player in.</summary>
    private static async Task<IResult> ConfirmEmail(
        ConfirmEmailRequest request, UserManager<AppUser> users, JwtTokenService tokens, RoleService roles,
        RefreshService refresh, HttpContext http)
    {
        if (string.IsNullOrWhiteSpace(request.Email) || string.IsNullOrWhiteSpace(request.Token)) return InvalidLink();
        var user = await users.FindByEmailAsync(request.Email.Trim());
        if (user is null) return InvalidLink();

        var result = await users.ConfirmEmailAsync(user, request.Token);
        if (!result.Succeeded) return InvalidLink();
        return Results.Ok(await ToAuthResponseAsync(user, tokens, roles, refresh, http));
    }

    /// <summary>Always 204, whether or not the address has an account, so it cannot be used to find out who is registered.</summary>
    private static async Task<IResult> ResendConfirmation(
        EmailRequest request, UserManager<AppUser> users, AccountMailer mailer)
    {
        if (!string.IsNullOrWhiteSpace(request.Email) && await users.FindByEmailAsync(request.Email.Trim()) is { EmailConfirmed: false } user)
            await mailer.SendConfirmationAsync(user);
        return Results.NoContent();
    }

    private static async Task<IResult> ForgotPassword(
        EmailRequest request, UserManager<AppUser> users, AccountMailer mailer)
    {
        if (!string.IsNullOrWhiteSpace(request.Email) && await users.FindByEmailAsync(request.Email.Trim()) is { } user)
            await mailer.SendPasswordResetAsync(user);
        return Results.NoContent();
    }

    private static async Task<IResult> ResetPassword(ResetPasswordRequest request, UserManager<AppUser> users, RefreshService refresh)
    {
        if (string.IsNullOrWhiteSpace(request.Email) || string.IsNullOrWhiteSpace(request.Token)) return InvalidLink();
        if (string.IsNullOrEmpty(request.NewPassword))
            return Results.Problem(statusCode: 400, title: "Enter a new password.");

        var user = await users.FindByEmailAsync(request.Email.Trim());
        if (user is null) return InvalidLink();

        var result = await users.ResetPasswordAsync(user, request.Token, request.NewPassword);
        if (!result.Succeeded)
        {
            if (result.Errors.Any(e => e.Code == "InvalidToken")) return InvalidLink();
            return Results.Problem(statusCode: 400, title: "That password is not allowed.",
                detail: string.Join(" ", result.Errors.Select(e => e.Description)));
        }

        // The link came from the player's inbox, so it also proves the address; and a lockout from failed guesses ends.
        if (!user.EmailConfirmed)
        {
            user.EmailConfirmed = true;
            await users.UpdateAsync(user);
        }
        await users.SetLockoutEndDateAsync(user, null);
        await users.ResetAccessFailedCountAsync(user);
        await refresh.RevokeAllAsync(user.Id); // a reset means the old password may have leaked: sign every device out
        return Results.NoContent();
    }

    /// <summary>The configured web origins plus this server's own address (the website is served from here in production).</summary>
    private static string[] AllowedOrigins(HttpContext http, IConfiguration config) =>
        [.. config.GetSection("Cors:Origins").Get<string[]>() ?? [], $"{http.Request.Scheme}://{http.Request.Host}"];

    /// <summary>The frontend origin to send the player back to, or null if it is not an allowed origin.</summary>
    private static string? ResolveReturnOrigin(HttpContext http, IConfiguration config, string? requested)
    {
        var origins = AllowedOrigins(http, config);
        // With nothing requested, go back to this server's own website when it serves one, else the first configured origin.
        var origin = (requested ?? origins.FirstOrDefault())?.TrimEnd('/');
        return origin is not null && origins.Contains(origin, StringComparer.OrdinalIgnoreCase) ? origin : null;
    }

    private static IResult GoogleStart(HttpContext http, IConfiguration config, string? returnUrl, string? inviteCode)
    {
        if (string.IsNullOrEmpty(config["Authentication:Google:ClientId"]))
            return Results.Problem(statusCode: 501, title: "Google sign-in is not set up on this server yet.");

        // Only ever redirect back to a configured frontend origin (prevents open redirects).
        var origin = ResolveReturnOrigin(http, config, returnUrl);
        if (origin is null)
            return Results.Problem(statusCode: 400, title: "That return address is not allowed.");

        var properties = new AuthenticationProperties
        {
            RedirectUri = $"/api/auth/google/callback?returnUrl={Uri.EscapeDataString(origin)}",
        };
        // A new Google account needs an invite just like an email one; carry the code through the round trip.
        if (!string.IsNullOrWhiteSpace(inviteCode)) properties.Items["invite"] = inviteCode;
        return Results.Challenge(properties, [GoogleScheme]);
    }

    private static async Task<IResult> GoogleCallback(
        HttpContext http,
        IConfiguration config,
        string? returnUrl,
        UserManager<AppUser> users,
        LanternDbContext db,
        JwtTokenService tokens,
        RoleService roles,
        InviteService invites,
        RefreshService refresh)
    {
        var origin = ResolveReturnOrigin(http, config, returnUrl);
        if (origin is null)
            return Results.Problem(statusCode: 400, title: "That return address is not allowed.");

        var external = await http.AuthenticateAsync(ExternalScheme);
        var email = external.Principal?.FindFirstValue(ClaimTypes.Email);
        if (!external.Succeeded || string.IsNullOrEmpty(email))
            return Results.Redirect($"{origin}/login#error=google");

        var user = await users.FindByEmailAsync(email);
        if (user is null)
        {
            var needsInvite = RequireInvite(config);
            string? invite = null;
            external.Properties?.Items.TryGetValue("invite", out invite);
            if (needsInvite && !await invites.TryRedeemAsync(invite))
            {
                await http.SignOutAsync(ExternalScheme);
                return Results.Redirect($"{origin}/login#error=invite");
            }

            user = new AppUser { Id = Guid.NewGuid(), UserName = email, Email = email, EmailConfirmed = true };
            var created = await users.CreateAsync(user);
            if (!created.Succeeded)
            {
                if (needsInvite) await invites.ReleaseAsync(invite);
                return Results.Redirect($"{origin}/login#error=google");
            }
            await db.GetOrCreateProfileAsync(user.Id);
        }
        else if (!user.EmailConfirmed)
        {
            // Someone may have registered this address with a password before its owner signed in with Google
            // (we do not confirm emails yet). Google proves ownership, so make the account the owner's:
            // drop any password that was set earlier.
            await users.RemovePasswordAsync(user);
            user.EmailConfirmed = true;
            await users.UpdateAsync(user);
        }

        await http.SignOutAsync(ExternalScheme);
        // No token in the URL at all: the session cookie is set here, and the page we send the player to
        // asks /api/auth/refresh for its access token.
        await refresh.IssueAsync(user, http);
        return Results.Redirect($"{origin}/auth/callback");
    }
}
