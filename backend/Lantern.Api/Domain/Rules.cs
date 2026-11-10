using System.Text.RegularExpressions;

namespace Lantern.Api.Domain;

/// <summary>A city: its middle point and a bounding box (used to import places from OpenStreetMap).</summary>
public sealed record CityInfo(string Id, double Lat, double Lng, double South, double West, double North, double East);

/// <summary>Cities a player can pick. Must stay in sync with src/data/cities.ts in the frontend.</summary>
public static class Cities
{
    public const string Default = "tbilisi";

    public static readonly IReadOnlyDictionary<string, CityInfo> All = new Dictionary<string, CityInfo>(StringComparer.Ordinal)
    {
        // Only Tbilisi for now. Rustavi (41.55, 45.00; box 41.50/44.95 to 41.62/45.10) and Batumi (41.6168, 41.6367;
        // box 41.58/41.58 to 41.70/41.70) can be added back here and in src/data/cities.ts when there is content for them.
        ["tbilisi"] = new("tbilisi", 41.7100, 44.7930, 41.62, 44.68, 41.80, 44.95),
    };

    public static bool IsKnown(string? id) => id is not null && All.ContainsKey(id);

    public static CityInfo Get(string? id) => id is not null && All.TryGetValue(id, out var city) ? city : All[Default];
}

/// <summary>Public nickname rules. Same pattern as NICKNAME_PATTERN in src/state/nickname.ts.</summary>
public static partial class NicknameRules
{
    [GeneratedRegex(@"^[\p{L}\p{N}_ ]{3,20}$")]
    private static partial Regex ValidPattern();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();

    /// <summary>Trim and collapse runs of whitespace into single spaces.</summary>
    public static string Normalize(string raw) => Whitespace().Replace(raw.Trim(), " ");

    public static bool IsValid(string normalized) => ValidPattern().IsMatch(normalized);
}

public static partial class QuestIds
{
    [GeneratedRegex(@"^[\w\-:.]{1,64}$")]
    private static partial Regex ValidPattern();

    public static bool IsValid(string? id) => id is not null && ValidPattern().IsMatch(id);
}
