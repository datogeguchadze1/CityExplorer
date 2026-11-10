using System.Net.Mail;
using System.Security.Claims;
using Lantern.Api.Data;
using Lantern.Api.Data.Entities;
using Lantern.Api.Dtos;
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

    public static void MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/auth").WithTags("Auth");
        group.MapPost("/register", Register).RequireRateLimiting(AuthRateLimitPolicy);
        group.MapPost("/login", Login).RequireRateLimiting(AuthRateLimitPolicy);
        group.MapPost("/confirm-email", ConfirmEmail).RequireRateLimiting(AuthRateLimitPolicy);
        group.MapPost("/resend-confirmation", ResendConfirmation).RequireRateLimiting(AuthRateLimitPolicy);
        group.MapPost("/forgot-password", ForgotPassword).RequireRateLimiting(AuthRateLimitPolicy);
        group.MapPost("/reset-password", ResetPassword).RequireRateLimiting(AuthRateLimitPolicy);
        group.MapGet("/google", GoogleStart);
        group.MapGet("/google/callback", GoogleCallback);
    }

    private static async Task<AuthResponse> ToAuthResponseAsync(AppUser user, JwtTokenService tokens, RoleService roles) =>
        new(tokens.CreateToken(user, await roles.GetRolesAsync(user)), new UserDto(user.Id, user.Email ?? ""));

    private static async Task<IResult> Register(
        RegisterRequest request,
        UserManager<AppUser> users,
        LanternDbContext db,
        JwtTokenService tokens,
        RoleService roles,
        AccountMailer mailer,
        IConfiguration config)
    {
        var email = request.Email?.Trim();
        if (string.IsNullOrEmpty(email) || !MailAddress.TryCreate(email, out _))
            return Results.Problem(statusCode: 400, title: "Enter a valid email address.");
        if (string.IsNullOrEmpty(request.Password))
            return Results.Problem(statusCode: 400, title: "Enter a password.");

        var user = new AppUser { Id = Guid.NewGuid(), UserName = email, Email = email };
        var result = await users.CreateAsync(user, request.Password);
        if (!result.Succeeded)
        {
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

        return Results.Ok(await ToAuthResponseAsync(user, tokens, roles));
    }

    private static async Task<IResult> Login(
        LoginRequest request,
        UserManager<AppUser> users,
        JwtTokenService tokens,
        RoleService roles,
        IConfiguration config)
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

        return Results.Ok(await ToAuthResponseAsync(user, tokens, roles));
    }

    private static IResult InvalidLink() =>
        Results.Problem(statusCode: 400, title: "This link is invalid or has expired. Ask for a new one.");

    /// <summary>The link in the confirmation email lands here (via the web app). Confirming also signs the player in.</summary>
    private static async Task<IResult> ConfirmEmail(
        ConfirmEmailRequest request, UserManager<AppUser> users, JwtTokenService tokens, RoleService roles)
    {
        if (string.IsNullOrWhiteSpace(request.Email) || string.IsNullOrWhiteSpace(request.Token)) return InvalidLink();
        var user = await users.FindByEmailAsync(request.Email.Trim());
        if (user is null) return InvalidLink();

        var result = await users.ConfirmEmailAsync(user, request.Token);
        if (!result.Succeeded) return InvalidLink();
        return Results.Ok(await ToAuthResponseAsync(user, tokens, roles));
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

    private static async Task<IResult> ResetPassword(ResetPasswordRequest request, UserManager<AppUser> users)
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
        return Results.NoContent();
    }

    private static string[] AllowedOrigins(IConfiguration config) =>
        config.GetSection("Cors:Origins").Get<string[]>() ?? [];

    /// <summary>The frontend origin to send the player back to, or null if it is not an allowed origin.</summary>
    private static string? ResolveReturnOrigin(IConfiguration config, string? requested)
    {
        var origins = AllowedOrigins(config);
        var origin = (requested ?? origins.FirstOrDefault())?.TrimEnd('/');
        return origin is not null && origins.Contains(origin, StringComparer.OrdinalIgnoreCase) ? origin : null;
    }

    private static IResult GoogleStart(IConfiguration config, string? returnUrl)
    {
        if (string.IsNullOrEmpty(config["Authentication:Google:ClientId"]))
            return Results.Problem(statusCode: 501, title: "Google sign-in is not set up on this server yet.");

        // Only ever redirect back to a configured frontend origin (prevents open redirects).
        var origin = ResolveReturnOrigin(config, returnUrl);
        if (origin is null)
            return Results.Problem(statusCode: 400, title: "That return address is not allowed.");

        var properties = new AuthenticationProperties
        {
            RedirectUri = $"/api/auth/google/callback?returnUrl={Uri.EscapeDataString(origin)}",
        };
        return Results.Challenge(properties, [GoogleScheme]);
    }

    private static async Task<IResult> GoogleCallback(
        HttpContext http,
        IConfiguration config,
        string? returnUrl,
        UserManager<AppUser> users,
        LanternDbContext db,
        JwtTokenService tokens,
        RoleService roles)
    {
        var origin = ResolveReturnOrigin(config, returnUrl);
        if (origin is null)
            return Results.Problem(statusCode: 400, title: "That return address is not allowed.");

        var external = await http.AuthenticateAsync(ExternalScheme);
        var email = external.Principal?.FindFirstValue(ClaimTypes.Email);
        if (!external.Succeeded || string.IsNullOrEmpty(email))
            return Results.Redirect($"{origin}/login#error=google");

        var user = await users.FindByEmailAsync(email);
        if (user is null)
        {
            user = new AppUser { Id = Guid.NewGuid(), UserName = email, Email = email, EmailConfirmed = true };
            var created = await users.CreateAsync(user);
            if (!created.Succeeded) return Results.Redirect($"{origin}/login#error=google");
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
        // The token travels in the URL fragment, which browsers never send to servers or put in logs.
        return Results.Redirect($"{origin}/auth/callback#token={tokens.CreateToken(user, await roles.GetRolesAsync(user))}");
    }
}
