namespace Lantern.Api.Data.Entities;

/// <summary>The numeric value is also the default number of points.</summary>
public enum QuestDifficulty
{
    Easy = 1,
    Medium = 2,
    Hard = 3,
}

public enum QuestStatus
{
    Open = 0,
    Completed = 1,
}

/// <summary>One of a player's three quests for one Georgian calendar day. Chosen once and then fixed for the day.</summary>
public class DailyQuest
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public DateOnly LocalDate { get; set; }

    public Guid PlaceId { get; set; }
    public Place Place { get; set; } = null!;

    public QuestDifficulty Difficulty { get; set; }
    public int Points { get; set; }
    public QuestStatus Status { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? CompletedAt { get; set; }
}
