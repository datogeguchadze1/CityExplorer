using Npgsql;

namespace Lantern.Api.Data;

/// <summary>Recognises the PostgreSQL errors the app handles on purpose. EF may wrap them, so the whole chain is searched.</summary>
public static class DbErrors
{
    /// <summary>A unique index refused the row (someone else saved the same nickname, quest, profile... first).</summary>
    public static bool IsUniqueViolation(Exception ex) => Has(ex, PostgresErrorCodes.UniqueViolation);

    /// <summary>
    /// A parallel request won: a duplicate key, a deadlock, or a serialization failure. The caller should drop its own
    /// work and read what the other request saved.
    /// </summary>
    public static bool IsConflict(Exception ex) =>
        Has(ex, PostgresErrorCodes.UniqueViolation, PostgresErrorCodes.DeadlockDetected, PostgresErrorCodes.SerializationFailure);

    private static bool Has(Exception ex, params string[] codes)
    {
        for (var e = ex; e is not null; e = e.InnerException)
            if (e is PostgresException pg && codes.Contains(pg.SqlState)) return true;
        return false;
    }
}
