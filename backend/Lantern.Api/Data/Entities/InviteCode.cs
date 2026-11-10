namespace Lantern.Api.Data.Entities;

/// <summary>A code that lets someone create an account while sign-up is invite-only (the closed beta).</summary>
public class InviteCode
{
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>Canonical form, e.g. "K7QM-X2RP". Unique.</summary>
    public string Code { get; set; } = "";

    /// <summary>How many accounts may be created with it (1 = a personal invite).</summary>
    public int MaxUses { get; set; } = 1;

    public int UsedCount { get; set; }

    /// <summary>A reminder for the admin, e.g. who it was given to.</summary>
    public string Note { get; set; } = "";

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? ExpiresAt { get; set; }
    public bool IsActive { get; set; } = true;
}
