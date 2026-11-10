namespace Lantern.Api.Data.Entities;

public enum PlaceSource
{
    /// <summary>Added by hand (by an admin). Preferred over imported places.</summary>
    Curated = 0,

    /// <summary>Imported from OpenStreetMap.</summary>
    Osm = 1,
}

/// <summary>A real place a quest can send the player to.</summary>
public class Place
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string CityId { get; set; } = "tbilisi";
    public PlaceSource Source { get; set; }

    /// <summary>OpenStreetMap element, e.g. "node/123" or "way/456". Null for curated places.</summary>
    public string? OsmId { get; set; }

    public string TitleKa { get; set; } = "";
    public string TitleEn { get; set; } = "";
    public string DescriptionKa { get; set; } = "";
    public string DescriptionEn { get; set; } = "";
    public string HintKa { get; set; } = "";
    public string HintEn { get; set; } = "";

    /// <summary>landmark, viewpoint, art, culture, history, nature, food, architecture or other.</summary>
    public string Category { get; set; } = "landmark";

    public double Lat { get; set; }
    public double Lng { get; set; }

    /// <summary>How close (in meters) the player must be for a photo to count.</summary>
    public int RadiusMeters { get; set; } = 100;

    public bool IsActive { get; set; } = true;

    /// <summary>Set for the hand-written places loaded from the curated content file; lets the loader update them later.</summary>
    public string? SeedKey { get; set; }

    /// <summary>True once an admin has edited an imported place; the OpenStreetMap import then leaves it alone.</summary>
    public bool EditedByAdmin { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
