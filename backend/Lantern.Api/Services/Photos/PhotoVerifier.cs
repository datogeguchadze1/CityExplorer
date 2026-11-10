using System.Text.Json;

namespace Lantern.Api.Services.Photos;

/// <summary>Settings for the proof-photo check (section "Verification" in configuration).</summary>
public sealed class VerificationOptions
{
    /// <summary>The model that looks at the photo. Opus 5.5 by default; "claude-haiku-5-5" is far cheaper if quality holds.</summary>
    public string Model { get; set; } = "claude-opus-5-5";

    /// <summary>An approved verdict below this confidence (0-100) still counts as a rejection.</summary>
    public int MinConfidence { get; set; } = 60;

    /// <summary>Without an API key, accept photos on GPS alone. For development only.</summary>
    public bool AllowGpsOnly { get; set; }

    /// <summary>Hard cap on AI checks per Georgian day, so a bug or abuse cannot run up the bill.</summary>
    public int DailyAiLimit { get; set; } = 500;

    /// <summary>Attempts allowed per quest (rejected ones count).</summary>
    public int MaxAttemptsPerQuest { get; set; } = 3;

    /// <summary>A position fix less accurate than this is refused: ask the player to wait for a better one.</summary>
    public int MaxAccuracyMeters { get; set; } = 150;

    /// <summary>At most this much of the reported accuracy is added to the place's radius as tolerance.</summary>
    public int AccuracyToleranceCapMeters { get; set; } = 100;
}

public sealed record PhotoCheck(
    byte[] Photo,
    byte[]? Selfie,
    string TitleEn,
    string TitleKa,
    string Category,
    string HintEn,
    double DistanceMeters,
    int RadiusMeters);

public sealed record PhotoVerdict(bool Approved, int Confidence, string Summary, string VerifiedBy);

/// <summary>The check could not be done (service down, over its limit, not set up). The player may simply try again.</summary>
public sealed class VerifierUnavailableException(string message, Exception? inner = null) : Exception(message, inner);

public interface IPhotoVerifier
{
    /// <summary>Short name stored with each submission, e.g. "anthropic".</summary>
    string Name { get; }

    Task<PhotoVerdict> VerifyAsync(PhotoCheck check, CancellationToken ct = default);
}

/// <summary>Development stand-in with no AI: accepts any photo (the GPS check has already passed).</summary>
public sealed class GpsOnlyPhotoVerifier : IPhotoVerifier
{
    public const string VerifierName = "gps-only";
    public string Name => VerifierName;

    public Task<PhotoVerdict> VerifyAsync(PhotoCheck check, CancellationToken ct = default) =>
        Task.FromResult(new PhotoVerdict(true, 100, "Accepted on location only (no AI check configured).", VerifierName));
}

/// <summary>Used when no AI key is set and GPS-only mode is off: every check says "not set up" instead of letting photos through.</summary>
public sealed class UnconfiguredPhotoVerifier : IPhotoVerifier
{
    public string Name => "unconfigured";

    public Task<PhotoVerdict> VerifyAsync(PhotoCheck check, CancellationToken ct = default) =>
        throw new VerifierUnavailableException("Photo checking is not set up on this server yet.");
}

/// <summary>Reads the model's answer: a JSON object with approved, confidence and summary.</summary>
public static class VerdictParser
{
    public static PhotoVerdict Parse(string text, string verifiedBy)
    {
        var start = text.IndexOf('{');
        var end = text.LastIndexOf('}');
        if (start < 0 || end <= start) throw new VerifierUnavailableException("The photo check gave an answer we could not read.");

        try
        {
            using var document = JsonDocument.Parse(text[start..(end + 1)]);
            var root = document.RootElement;
            if (!root.TryGetProperty("approved", out var approved) || approved.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
                throw new VerifierUnavailableException("The photo check gave an answer we could not read.");

            var confidence = root.TryGetProperty("confidence", out var c) && c.TryGetInt32(out var n) ? n : 50;
            var summary = root.TryGetProperty("summary", out var s) && s.ValueKind == JsonValueKind.String ? s.GetString()! : "";
            if (summary.Length > 300) summary = summary[..300];

            return new PhotoVerdict(approved.GetBoolean(), Math.Clamp(confidence, 0, 100), summary.Trim(), verifiedBy);
        }
        catch (JsonException ex)
        {
            throw new VerifierUnavailableException("The photo check gave an answer we could not read.", ex);
        }
    }
}
