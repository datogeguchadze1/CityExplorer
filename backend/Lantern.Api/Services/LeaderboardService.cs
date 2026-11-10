using Lantern.Api.Data;
using Lantern.Api.Data.Entities;
using Lantern.Api.Domain;
using Lantern.Api.Dtos;
using Microsoft.EntityFrameworkCore;

namespace Lantern.Api.Services;

public enum BoardScope
{
    /// <summary>Everything since the player joined.</summary>
    All,

    /// <summary>Monday to Sunday of the current week (Georgian dates).</summary>
    Week,

    /// <summary>The season that includes today, if there is one.</summary>
    Season,
}

/// <summary>Builds the public rankings. Week and season boards are summed from completions by Georgian date; all-time uses the player's total.</summary>
public sealed class LeaderboardService(LanternDbContext db, TimeProvider clock)
{
    public const int Size = 100;

    public DateOnly Today => GeorgiaTime.Today(clock);

    /// <summary>Monday of today's week through the following Sunday.</summary>
    public (DateOnly From, DateOnly To) Week()
    {
        var today = Today;
        var monday = today.AddDays(-(((int)today.DayOfWeek + 6) % 7));
        return (monday, monday.AddDays(6));
    }

    public Task<Season?> CurrentSeasonAsync(CancellationToken ct = default)
    {
        var today = Today;
        return db.Seasons.AsNoTracking().FirstOrDefaultAsync(s => s.StartsOn <= today && s.EndsOn >= today, ct);
    }

    public SeasonDto ToDto(Season s) =>
        new(s.Id, s.Name, s.StartsOn.ToString("yyyy-MM-dd"), s.EndsOn.ToString("yyyy-MM-dd"), s.Prize,
            Math.Max(0, s.EndsOn.DayNumber - Today.DayNumber + 1));

    /// <summary>Best first. Only players with a nickname and at least one point in the period appear.</summary>
    public async Task<List<LeaderboardEntryDto>?> GetAsync(BoardScope scope, CancellationToken ct = default)
    {
        var today = Today;
        List<(string Nickname, string CityId, int Points, int Streak, DateOnly? Last)> rows;

        if (scope == BoardScope.All)
        {
            rows = (await db.Profiles.AsNoTracking()
                    .Where(p => p.Nickname != null && p.Points > 0)
                    .OrderByDescending(p => p.Points).ThenBy(p => p.Nickname)
                    .Take(Size)
                    .Select(p => new { p.Nickname, p.CityId, p.Points, p.Streak, p.LastCompletedDate })
                    .ToListAsync(ct))
                .Select(p => (p.Nickname!, p.CityId, p.Points, p.Streak, p.LastCompletedDate))
                .ToList();
        }
        else
        {
            DateOnly from, to;
            if (scope == BoardScope.Week)
            {
                (from, to) = Week();
            }
            else
            {
                if (await CurrentSeasonAsync(ct) is not { } season) return null; // no season right now
                (from, to) = (season.StartsOn, season.EndsOn);
            }

            var fromUtc = from.ToDateTime(TimeOnly.MinValue) - GeorgiaTime.Offset;
            var toUtc = to.AddDays(1).ToDateTime(TimeOnly.MinValue) - GeorgiaTime.Offset;
            var sums = db.Completions.AsNoTracking()
                .Where(c => c.CompletedAt >= fromUtc && c.CompletedAt < toUtc)
                .GroupBy(c => c.UserId)
                .Select(g => new { UserId = g.Key, Points = g.Sum(c => c.Points) });

            rows = (await (from s in sums
                           join p in db.Profiles.AsNoTracking() on s.UserId equals p.UserId
                           where p.Nickname != null && s.Points > 0
                           orderby s.Points descending, p.Nickname
                           select new { p.Nickname, p.CityId, s.Points, p.Streak, p.LastCompletedDate })
                    .Take(Size)
                    .ToListAsync(ct))
                .Select(p => (p.Nickname!, p.CityId, p.Points, p.Streak, p.LastCompletedDate))
                .ToList();
        }

        return rows
            .Select(r => new LeaderboardEntryDto(r.Nickname, r.CityId, r.Points, StreakCalculator.Effective(r.Streak, r.Last, today)))
            .ToList();
    }
}
