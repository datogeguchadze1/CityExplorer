namespace Lantern.Api.Dtos;

// ---- auth ----
public sealed record RegisterRequest(string? Email, string? Password, string? InviteCode = null);

/// <summary>What the sign-up screen needs to know before it shows its form.</summary>
public sealed record AuthOptionsResponse(bool InviteRequired);

// ---- admin: invite codes ----
public sealed record CreateInvitesRequest(int Count, int MaxUses, string? Note, int? ExpiresInDays);
public sealed record InviteDto(Guid Id, string Code, int MaxUses, int UsedCount, string Note, DateTime CreatedAt, DateTime? ExpiresAt, bool IsActive);
public sealed record LoginRequest(string? Email, string? Password);
public sealed record UserDto(Guid Id, string Email);
public sealed record AuthResponse(string Token, UserDto User);

/// <summary>Sent instead of a token when the address still has to be confirmed by email.</summary>
public sealed record ConfirmationRequiredResponse(bool ConfirmationRequired, string Email);
public sealed record EmailRequest(string? Email);
public sealed record ConfirmEmailRequest(string? Email, string? Token);
public sealed record ResetPasswordRequest(string? Email, string? Token, string? NewPassword);

// ---- the signed-in player ----
public sealed record MeResponse(
    Guid Id,
    string Email,
    string? Nickname,
    string CityId,
    int Points,
    int Streak,
    decimal Km,
    bool Onboarded,
    List<string> Completed,
    bool IsAdmin);

/// <summary>All the app may change about itself: its city and whether the welcome screen is done.</summary>
public sealed record SettingsRequest(string? CityId, bool Onboarded);

public sealed record NicknameRequest(string? Nickname);

/// <summary>Confirms deleting the account: the word DELETE, and the password for accounts that have one.</summary>
public sealed record DeleteAccountRequest(string? Confirm, string? Password);
public sealed record NicknameResponse(string Nickname);

// ---- public ranking ----
public sealed record LeaderboardEntryDto(string Nickname, string CityId, int Points, int Streak);

// ---- tours ----
public sealed record TourSummaryDto(string Slug, Localized Title, Localized Description, int Minutes, int StopCount, int VisitedCount);
public sealed record TourStopDto(int Position, PlaceDto Place, bool Visited);
public sealed record TourDto(string Slug, Localized Title, Localized Description, int Minutes, List<TourStopDto> Stops);

// ---- seasons ----
public sealed record SeasonDto(Guid Id, string Name, string StartsOn, string EndsOn, string? Prize, int DaysLeft);
public sealed record LeaderboardInfoResponse(string Today, string WeekFrom, string WeekTo, SeasonDto? Season);
public sealed record SeasonUpsertRequest(string? Name, string? StartsOn, string? EndsOn, string? Prize);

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
