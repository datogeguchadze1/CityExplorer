using System.Net.Mail;
using System.Security.Claims;
using Lantern.Api.Data;
using Lantern.Api.Data.Entities;
using Lantern.Api.Dtos;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;

namespace Lantern.Api.Auth;

public static class AuthEndpoints
{
    /// <summary>Cookie scheme used only for the few seconds of the Google sign-in handshake.</summary>
    public const string ExternalScheme = "External";
    public const string GoogleScheme = "Google";

    public static void MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/auth").WithTags("Auth");
        group.MapPost("/register", Register);
        group.MapPost("/login", Login);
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
        RoleService roles)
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
        return Results.Ok(await ToAuthResponseAsync(user, tokens, roles));
    }

    private static async Task<IResult> Login(
        LoginRequest request,
        UserManager<AppUser> users,
        JwtTokenService tokens,
        RoleService roles)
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
        return Results.Ok(await ToAuthResponseAsync(user, tokens, roles));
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
