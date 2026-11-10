namespace Lantern.Api.Dtos;

// ---- auth ----
public sealed record RegisterRequest(string? Email, string? Password);
public sealed record LoginRequest(string? Email, string? Password);
public sealed record UserDto(Guid Id, string Email);
public sealed record AuthResponse(string Token, UserDto User);

// ---- the signed-in player ----
public sealed record MeResponse(
    Guid Id,
    string Email,
    string? Nickname,
    string CityId,
    int Points,
    int Streak,
    decimal Km,
    List<int> Days,
    bool Onboarded,
    List<string> Unlocked,
    List<string> Completed,
    bool IsAdmin);

public sealed record ProgressRequest(
    string? CityId,
    int Points,
    int Streak,
    decimal Km,
    List<int>? Days,
    List<string>? Unlocked,
    bool Onboarded);

public sealed record NicknameRequest(string? Nickname);
public sealed record NicknameResponse(string Nickname);

public sealed record CompletionItem(string? QuestId, int Points);
public sealed record CompletionsRequest(List<CompletionItem>? Items);

// ---- public ranking ----
public sealed record LeaderboardEntryDto(string Nickname, string CityId, int Points, int Streak);

// ---- quests ----
public sealed record Localized(string Ka, string En);

public sealed record PlaceDto(
    Guid Id,
    Localized Title,
    Localized Description,
    Localized Hint,
    string Category,
    double Lat,
    double Lng,
    int RadiusMeters,
    string Source);

/// <param name="Difficulty">"easy", "medium" or "hard"</param>
/// <param name="Status">"open" or "completed"</param>
/// <param name="DistanceMeters">From the position the app sent (or the city centre), for display only.</param>
public sealed record QuestDto(Guid Id, string Difficulty, int Points, string Status, int DistanceMeters, PlaceDto Place);

/// <param name="Date">Today's date in Georgia, yyyy-MM-dd.</param>
public sealed record TodayQuestsResponse(string Date, List<QuestDto> Quests);

// ---- admin: places ----
public sealed record PlaceUpsertRequest(
    string? CityId,
    string? TitleKa,
    string? TitleEn,
    string? DescriptionKa,
    string? DescriptionEn,
    string? HintKa,
    string? HintEn,
    string? Category,
    double Lat,
    double Lng,
    int RadiusMeters,
    bool IsActive);

public sealed record AdminPlaceDto(
    Guid Id,
    string CityId,
    string Source,
    string? OsmId,
    string TitleKa,
    string TitleEn,
    string DescriptionKa,
    string DescriptionEn,
    string HintKa,
    string HintEn,
    string Category,
    double Lat,
    double Lng,
    int RadiusMeters,
    bool IsActive);

public sealed record AdminPlacesResponse(int Total, List<AdminPlaceDto> Items);
