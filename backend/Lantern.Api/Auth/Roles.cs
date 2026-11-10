using Lantern.Api.Data.Entities;
using Microsoft.AspNetCore.Identity;

namespace Lantern.Api.Auth;

public static class Roles
{
    public const string Admin = "Admin";
}

public static class Policies
{
    public const string Admin = "Admin";
}

/// <summary>
/// Looks up a player's roles for the login token. The account whose email matches <c>Admin:Email</c>
/// in configuration is made an admin the first time it signs in.
/// </summary>
public sealed class RoleService(
    UserManager<AppUser> users,
    RoleManager<IdentityRole<Guid>> roleManager,
    IConfiguration config,
    IHostEnvironment environment)
{
    public async Task<IList<string>> GetRolesAsync(AppUser user)
    {
        var adminEmail = config["Admin:Email"];
        var isAdminEmail = !string.IsNullOrWhiteSpace(adminEmail)
                           && string.Equals(user.Email, adminEmail, StringComparison.OrdinalIgnoreCase);

        // Only trust the email if it is confirmed (Google confirms it; the email link flow does too).
        // In development, confirmation is skipped so a local admin account is easy to create.
        if (isAdminEmail && (user.EmailConfirmed || environment.IsDevelopment())
                         && !await users.IsInRoleAsync(user, Roles.Admin))
        {
            if (!await roleManager.RoleExistsAsync(Roles.Admin))
                await roleManager.CreateAsync(new IdentityRole<Guid>(Roles.Admin) { Id = Guid.NewGuid() });
            await users.AddToRoleAsync(user, Roles.Admin);
        }

        return await users.GetRolesAsync(user);
    }
}
