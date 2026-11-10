using System.Security.Cryptography;
using Lantern.Api.Data;
using Lantern.Api.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace Lantern.Api.Services;

/// <summary>Creates invite codes and spends them. Spending is one atomic database update, so a code with one use left can never be used twice.</summary>
public sealed class InviteService(LanternDbContext db, TimeProvider clock)
{
    // No 0/O/1/I/L: codes get read out loud and typed on phones.
    private const string Alphabet = "ABCDEFGHJKMNPQRSTUVWXYZ23456789";

    /// <summary>The form codes are stored in: upper case, "XXXX-XXXX". Null if the text cannot be a code.</summary>
    public static string? Normalize(string? input)
    {
        if (string.IsNullOrWhiteSpace(input)) return null;
        var letters = new string(input.Where(char.IsLetterOrDigit).Select(char.ToUpperInvariant).ToArray());
        return letters.Length == 8 ? $"{letters[..4]}-{letters[4..]}" : null;
    }

    public static string NewCode()
    {
        Span<char> chars = stackalloc char[9];
        for (var i = 0; i < 9; i++)
            chars[i] = i == 4 ? '-' : Alphabet[RandomNumberGenerator.GetInt32(Alphabet.Length)];
        return new string(chars);
    }

    public async Task<List<InviteCode>> CreateAsync(int count, int maxUses, string note, int? expiresInDays, CancellationToken ct = default)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var codes = Enumerable.Range(0, count).Select(_ => new InviteCode
        {
            Code = NewCode(),
            MaxUses = maxUses,
            Note = note,
            CreatedAt = now,
            ExpiresAt = expiresInDays is { } days ? now.AddDays(days) : null,
        }).ToList();
        db.InviteCodes.AddRange(codes);
        await db.SaveChangesAsync(ct);
        return codes;
    }

    /// <summary>Uses one slot of the code. False if it does not exist, is switched off, expired or already fully used.</summary>
    public async Task<bool> TryRedeemAsync(string? input, CancellationToken ct = default)
    {
        var code = Normalize(input);
        if (code is null) return false;
        var now = clock.GetUtcNow().UtcDateTime;
        var changed = await db.InviteCodes
            .Where(c => c.Code == code && c.IsActive && c.UsedCount < c.MaxUses && (c.ExpiresAt == null || c.ExpiresAt > now))
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.UsedCount, c => c.UsedCount + 1), ct);
        return changed == 1;
    }

    /// <summary>Gives the slot back (the account could not be created after all).</summary>
    public async Task ReleaseAsync(string? input, CancellationToken ct = default)
    {
        var code = Normalize(input);
        if (code is null) return;
        await db.InviteCodes
            .Where(c => c.Code == code && c.UsedCount > 0)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.UsedCount, c => c.UsedCount - 1), ct);
    }
}
