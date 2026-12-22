using Npgsql;

namespace Lantern.Api.Data;

public static class PostgresConnection
{
    /// <summary>Supabase's transaction pooler, the one meant for apps that start and stop often.</summary>
    private const int TransactionPoolerPort = 6543;

    /// <summary>Adds what Supabase needs, so the string from its dashboard (Connect, .NET) can be pasted unchanged.</summary>
    public static string? Prepare(string? connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString)) return connectionString;
        var settings = new NpgsqlConnectionStringBuilder(connectionString)
        {
            GssEncryptionMode = GssEncryptionMode.Disable, // Kerberos: never used, and its library is not in the container
        };
        if (settings.Port == TransactionPoolerPort)
            settings.NoResetOnClose = true; // the pooler hands connections around itself; a reset would hit someone else's
        if (settings.Host is { } host && (host.EndsWith(".supabase.com") || host.EndsWith(".supabase.co")) && settings.SslMode < SslMode.Require)
            settings.SslMode = SslMode.Require; // never fall back to an unencrypted connection over the internet
        return settings.ConnectionString;
    }
}
