using System.Security.Cryptography;
using System.Text;
using Lantern.Api.Data;
using Lantern.Api.Data.Entities;
using Lantern.Api.Domain;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Lantern.Api.Services;

/// <summary>Picks each player's three quests for the day from the real places around them.</summary>
public sealed class QuestService(LanternDbContext db, TimeProvider clock)
{
    /// <summary>Only places this close to the player are considered.</summary>
    public const double SearchRadiusMeters = 9_000;

    /// <summary>A place is a candidate if it fits the difficulty almost as well (within this many meters of score) as the best one.</summary>
    public const double FitToleranceMeters = 400;

    /// <summary>
    /// A hand-picked place is used whenever one fits the difficulty's distance this closely (at least 400 m, or 40% of the target),
    /// even if an imported place fits slightly better. Only when no hand-picked place fits does the choice fall back to imported ones.
    /// </summary>
    public static double CuratedFitMeters(double target) => Math.Max(400, target * 0.4);

    /// <summary>Don't repeat a place the player was sent to within this many days (if there are other choices).</summary>
    public const int NoRepeatDays = 14;

    /// <summary>How far from the player each difficulty aims: easy is near, hard is a real walk.</summary>
    private static readonly (QuestDifficulty Difficulty, double TargetMeters)[] Bands =
    [
        (QuestDifficulty.Easy, 500),
        (QuestDifficulty.Medium, 2_000),
        (QuestDifficulty.Hard, 4_500),
    ];

    /// <summary>Today's date in Georgia, the day the quests belong to.</summary>
    public DateOnly Today => GeorgiaTime.Today(clock);

    /// <summary>
    /// Returns today's quests, creating the missing ones on the first call of the day. After that the
    /// same quests are returned wherever the player is, so moving or refreshing cannot reroll an easier set.
    /// The player's position is only used to choose; it is not stored.
    /// </summary>
    public async Task<List<DailyQuest>> GetOrCreateTodayAsync(Guid userId, double lat, double lng, CancellationToken ct = default)
    {
        // Several first requests can arrive together (the app, a second tab, a retry). If one loses the race to
        // create the quests, try again: it will then find the winner's quests (or add whatever is still missing).
        var result = new List<DailyQuest>();
        for (var attempt = 0; attempt < 4; attempt++)
        {
            var (quests, conflict) = await GetOrCreateOnceAsync(userId, lat, lng, ct);
            result = quests;
            if (!conflict || quests.Count >= Bands.Length) break;
            await Task.Delay(50 * (attempt + 1), ct);
        }
        return result;
    }

    private async Task<(List<DailyQuest> Quests, bool Conflict)> GetOrCreateOnceAsync(Guid userId, double lat, double lng, CancellationToken ct)
    {
        var today = GeorgiaTime.Today(clock);
        var existing = await LoadAsync(userId, today, ct);
        if (existing.Count >= Bands.Length) return (existing, false);

        var have = existing.Select(q => q.Difficulty).ToHashSet();
        var used = existing.Select(q => q.PlaceId).ToHashSet();

        var recent = (await db.DailyQuests.AsNoTracking()
                .Where(q => q.UserId == userId && q.LocalDate >= today.AddDays(-NoRepeatDays) && q.LocalDate < today)
                .Select(q => q.PlaceId)
                .Distinct()
                .ToListAsync(ct))
            .ToHashSet();

        var box = Geo.BoundingBox(lat, lng, SearchRadiusMeters);
        var nearby = (await db.Places.AsNoTracking()
                .Where(p => p.IsActive && p.Lat >= box.MinLat && p.Lat <= box.MaxLat && p.Lng >= box.MinLng && p.Lng <= box.MaxLng)
                .ToListAsync(ct))
            .Select(p => (Place: p, Distance: Geo.DistanceMeters(lat, lng, p.Lat, p.Lng)))
            .Where(x => x.Distance <= SearchRadiusMeters)
            .ToList();

        var random = new Random(StableSeed(userId, today));
        foreach (var (difficulty, target) in Bands)
        {
            if (have.Contains(difficulty)) continue;

            var pool = nearby.Where(x => !used.Contains(x.Place.Id)).ToList();
            var fresh = pool.Where(x => !recent.Contains(x.Place.Id)).ToList();
            if (fresh.Count > 0) pool = fresh;
            var curatedFit = pool.Where(x => x.Place.Source == PlaceSource.Curated && Math.Abs(x.Distance - target) <= CuratedFitMeters(target)).ToList();
            if (curatedFit.Count > 0) pool = curatedFit;
            if (pool.Count == 0) continue;

            // Rank by how far each place is from this difficulty's target distance; hand-made places count for more
            // than imported ones. Then choose randomly, but only among places almost as good a fit as the best one,
            // so variety never turns an "easy" quest into a long walk.
            var ranked = pool
                .Select(x => (x.Place, Score: Math.Abs(x.Distance - target) * (x.Place.Source == PlaceSource.Curated ? 1.0 : 1.5)))
                .OrderBy(x => x.Score)
                .ToList();
            var close = ranked.Where(x => x.Score <= ranked[0].Score + FitToleranceMeters).Take(5).ToList();
            var choice = close[random.Next(close.Count)].Place;
            var distance = pool.First(x => x.Place.Id == choice.Id).Distance;

            db.DailyQuests.Add(new DailyQuest
            {
                UserId = userId,
                LocalDate = today,
                PlaceId = choice.Id,
                Difficulty = difficulty,
                Points = (int)difficulty,
                DistanceMeters = Math.Round(distance, 0),
                Status = QuestStatus.Open,
            });
            used.Add(choice.Id);
        }

        var conflict = false;
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (Exception ex) when (HasSqlError(ex, PostgresErrorCodes.UniqueViolation, PostgresErrorCodes.DeadlockDetected))
        {
            conflict = true;
            // A parallel first request got there first (duplicate key), or the database chose this one as the loser of a
            // deadlock between them. Either way the other request is creating today's quests: forget ours and read theirs
            // (the read waits for their commit). EF may wrap the SQL error, so look through the whole chain.
            db.ChangeTracker.Clear();
        }

        return (await LoadAsync(userId, today, ct), conflict);
    }

    private static bool HasSqlError(Exception ex, params string[] codes)
    {
        for (var e = ex; e is not null; e = e.InnerException!)
            if (e is PostgresException sql && codes.Contains(sql.SqlState)) return true;
        return false;
    }

    private async Task<List<DailyQuest>> LoadAsync(Guid userId, DateOnly today, CancellationToken ct)
    {
        var quests = await db.DailyQuests.Include(q => q.Place)
            .Where(q => q.UserId == userId && q.LocalDate == today)
            .ToListAsync(ct);
        return quests.OrderBy(q => q.Difficulty).ToList();
    }

    /// <summary>Same player + same day always gives the same seed, so the choice is repeatable (and testable).</summary>
    private static int StableSeed(Guid userId, DateOnly day)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes($"{userId:N}|{day:yyyy-MM-dd}"));
        return BitConverter.ToInt32(hash, 0);
    }
}
