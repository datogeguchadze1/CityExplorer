using System.Text.RegularExpressions;

namespace Lantern.Api.Domain;

/// <summary>Cities a player can pick. Must stay in sync with src/data/cities.ts in the frontend.</summary>
public static class Cities
{
    public const string Default = "tbilisi";
    public static readonly IReadOnlySet<string> Known = new HashSet<string>(StringComparer.Ordinal)
    {
        "tbilisi", "rustavi", "batumi",
    };

    public static bool IsKnown(string? id) => id is not null && Known.Contains(id);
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
