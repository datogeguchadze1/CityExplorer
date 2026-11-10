using Microsoft.AspNetCore.Identity;

namespace Lantern.Api.Data.Entities;

/// <summary>An account. Identity owns the email and password hash; game data lives in <see cref="PlayerProfile"/>.</summary>
public class AppUser : IdentityUser<Guid>
{
    public PlayerProfile? Profile { get; set; }
}
