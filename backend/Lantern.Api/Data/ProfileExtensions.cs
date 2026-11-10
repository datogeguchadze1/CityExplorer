using Lantern.Api.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace Lantern.Api.Data;

public static class ProfileExtensions
{
    /// <summary>
    /// Returns the player's profile, creating an empty one if it is missing
    /// (it should always exist after registration, but this keeps the API forgiving).
    /// </summary>
    public static async Task<PlayerProfile> GetOrCreateProfileAsync(
        this LanternDbContext db, Guid userId, CancellationToken ct = default)
    {
        var profile = await db.Profiles.FirstOrDefaultAsync(p => p.UserId == userId, ct);
        if (profile is not null) return profile;

        profile = new PlayerProfile { UserId = userId };
        db.Profiles.Add(profile);
        try
        {
            await db.SaveChangesAsync(ct);
            return profile;
        }
        catch (Exception ex) when (ex is DbUpdateException || ex.InnerException is DbUpdateException) // EF may wrap it in a transient-failure error
        {
            // Another request created it first.
            db.Entry(profile).State = EntityState.Detached;
            return await db.Profiles.FirstAsync(p => p.UserId == userId, ct);
        }
    }
}
