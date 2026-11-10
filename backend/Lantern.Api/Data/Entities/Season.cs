namespace Lantern.Api.Data.Entities;

/// <summary>A competition period. Players' season points are what they earned between the two dates (Georgian dates, both included).</summary>
public class Season
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "";
    public DateOnly StartsOn { get; set; }
    public DateOnly EndsOn { get; set; }

    /// <summary>Shown in the app only if an admin wrote one. Nothing is promised unless it is here.</summary>
    public string? Prize { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
