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
    List<string> Completed);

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
