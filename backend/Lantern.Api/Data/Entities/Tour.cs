namespace Lantern.Api.Data.Entities;

/// <summary>A free, ordered walk through real places. It guides the player; the daily quests still decide what earns points.</summary>
public class Tour
{
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>Short stable name used in the web address, e.g. "old-tbilisi". Unique.</summary>
    public string Slug { get; set; } = "";

    public string TitleKa { get; set; } = "";
    public string TitleEn { get; set; } = "";
    public string DescriptionKa { get; set; } = "";
    public string DescriptionEn { get; set; } = "";

    /// <summary>A rough walking time including stops.</summary>
    public int EstimatedMinutes { get; set; }

    public int SortOrder { get; set; }
    public bool IsActive { get; set; } = true;

    public List<TourStop> Stops { get; set; } = [];
}

public class TourStop
{
    public Guid TourId { get; set; }
    public Tour Tour { get; set; } = null!;

    /// <summary>1, 2, 3... the order to visit them in.</summary>
    public int Position { get; set; }

    public Guid PlaceId { get; set; }
    public Place Place { get; set; } = null!;
}
