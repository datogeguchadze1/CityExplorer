namespace Lantern.Api.Data.Entities;

/// <summary>
/// A sign-in session. The browser holds the random token in an httpOnly cookie; only its SHA-256 hash is stored here,
/// so a copy of the database cannot be used to sign in. Every use swaps it for a new one (rotation).
/// </summary>
public class RefreshToken
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }

    /// <summary>SHA-256 of the token, hex. Unique.</summary>
    public string TokenHash { get; set; } = "";

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime ExpiresAt { get; set; }

    /// <summary>Set when the token was used up (rotated) or the player signed out.</summary>
    public DateTime? RevokedAt { get; set; }

    /// <summary>True if it was revoked because a newer token replaced it (as opposed to signing out).</summary>
    public bool Rotated { get; set; }

    public string UserAgent { get; set; } = "";
}
