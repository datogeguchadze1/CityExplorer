namespace Lantern.Api.Data.Entities;

/// <summary>Game state for one player (1:1 with <see cref="AppUser"/>).</summary>
public class PlayerProfile
{
    public Guid UserId { get; set; }
    public AppUser User { get; set; } = null!;

    /// <summary>Public name shown on the ranking. Null until the player picks one. Unique ignoring case.</summary>
    public string? Nickname { get; set; }

    public string CityId { get; set; } = "tbilisi";
    public int Points { get; set; }
    public int Streak { get; set; }
    public decimal Km { get; set; }

    /// <summary>Days of the current month the player completed a quest.</summary>
    public List<int> Days { get; set; } = [];

    /// <summary>Unlocked tour pack ids, and "catalogue".</summary>
    public List<string> Unlocked { get; set; } = [];

    public bool Onboarded { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
