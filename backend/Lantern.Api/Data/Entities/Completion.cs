namespace Lantern.Api.Data.Entities;

/// <summary>A quest a player has finished. One row per (player, quest).</summary>
public class Completion
{
    public long Id { get; set; }
    public Guid UserId { get; set; }
    public string QuestId { get; set; } = "";
    public int Points { get; set; }
    public DateTime CompletedAt { get; set; } = DateTime.UtcNow;
}
