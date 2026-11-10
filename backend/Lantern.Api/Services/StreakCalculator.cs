namespace Lantern.Api.Services;

/// <summary>Streak rules. A streak is the number of Georgian calendar days in a row with at least one completed quest.</summary>
public static class StreakCalculator
{
    /// <summary>The streak after completing a quest today.</summary>
    public static int AfterCompletion(int currentStreak, DateOnly? lastCompleted, DateOnly today)
    {
        if (lastCompleted == today) return Math.Max(1, currentStreak);          // a second quest today changes nothing
        if (lastCompleted == today.AddDays(-1)) return Math.Max(0, currentStreak) + 1; // yesterday: the chain continues
        return 1;                                                                // a gap (or the first ever): start again
    }

    /// <summary>The streak to show right now: still alive if the last quest was today or yesterday, otherwise broken.</summary>
    public static int Effective(int storedStreak, DateOnly? lastCompleted, DateOnly today) =>
        lastCompleted is { } last && last >= today.AddDays(-1) ? storedStreak : 0;
}
