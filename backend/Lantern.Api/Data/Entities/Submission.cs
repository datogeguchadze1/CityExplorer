namespace Lantern.Api.Data.Entities;

public enum SubmissionStatus
{
    Approved = 1,
    Rejected = 2,
}

/// <summary>
/// One attempt to complete a quest with a photo. Rejected attempts are kept (without the photo) so the
/// per-quest attempt limit can be enforced and mistakes can be investigated.
/// </summary>
public class Submission
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }

    public Guid DailyQuestId { get; set; }
    public DailyQuest DailyQuest { get; set; } = null!;

    public SubmissionStatus Status { get; set; }

    /// <summary>too_far, photo_reused or photo_rejected for rejected attempts; null when approved.</summary>
    public string? RejectReason { get; set; }

    // Where the phone said it was, and how far that is from the place. Kept for a limited time (see retention).
    public double? Lat { get; set; }
    public double? Lng { get; set; }
    public double? AccuracyMeters { get; set; }
    public double? DistanceMeters { get; set; }

    /// <summary>Where the stored copy of the photo lives (approved attempts only). Never a public URL.</summary>
    public string? PhotoPath { get; set; }
    public string? SelfiePath { get; set; }

    /// <summary>SHA-256 of the processed photo and a 64-bit perceptual hash, used to spot reused photos.</summary>
    public string? Sha256 { get; set; }
    public long? PHash { get; set; }

    /// <summary>"anthropic" or "gps-only".</summary>
    public string? VerifiedBy { get; set; }
    public int? Confidence { get; set; }
    public string? Summary { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
