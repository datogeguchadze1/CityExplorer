namespace Lantern.Api.Data.Entities;

/// <summary>
/// Game state for one player (1:1 with <see cref="AppUser"/>).
/// Points, streak and km are written only by the server, when a quest photo is approved.
/// </summary>
public class PlayerProfile
{
    public Guid UserId { get; set; }
    public AppUser User { get; set; } = null!;

    /// <summary>Public name shown on the ranking. Null until the player picks one. Unique ignoring case.</summary>
    public string? Nickname { get; set; }

    public string CityId { get; set; } = "tbilisi";
    public int Points { get; set; }

    /// <summary>Days in a row with a completed quest, as of <see cref="LastCompletedDate"/> (see StreakCalculator).</summary>
    public int Streak { get; set; }

    /// <summary>The Georgian calendar day of the player's latest completed quest.</summary>
    public DateOnly? LastCompletedDate { get; set; }

    public decimal Km { get; set; }

    public bool Onboarded { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
