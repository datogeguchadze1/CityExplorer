using Npgsql;

namespace Lantern.Api.Data;

/// <summary>
/// Accepts the connection string in either form: Npgsql's "Host=...;Password=..." or the postgresql://user:password@host:port/db
/// link that Supabase's dashboard shows (Connect, Session pooler), so it can be pasted as it is.
/// </summary>
public static class PostgresConnection
{
    public static string Normalize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return "";
        value = value.Trim();
        if (!value.StartsWith("postgres://", StringComparison.OrdinalIgnoreCase) && !value.StartsWith("postgresql://", StringComparison.OrdinalIgnoreCase))
            return value;

        var uri = new Uri(value);
        var userInfo = uri.UserInfo.Split(':', 2);
        var builder = new NpgsqlConnectionStringBuilder
        {
            Host = uri.Host,
            Port = uri.IsDefaultPort || uri.Port <= 0 ? 5432 : uri.Port,
            Database = Uri.UnescapeDataString(uri.AbsolutePath.TrimStart('/')) is { Length: > 0 } db ? db : "postgres",
            Username = Uri.UnescapeDataString(userInfo[0]),
            Password = userInfo.Length > 1 ? Uri.UnescapeDataString(userInfo[1]) : null,
            // A hosted database is always reached over TLS.
            SslMode = SslMode.Require,
        };

        // Options in the link (?sslmode=verify-full&...) win over the defaults above.
        foreach (var pair in uri.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = pair.Split('=', 2);
            var key = Uri.UnescapeDataString(parts[0]);
            var val = parts.Length > 1 ? Uri.UnescapeDataString(parts[1]) : "";
            if (key.Equals("sslmode", StringComparison.OrdinalIgnoreCase))
                builder.SslMode = Enum.Parse<SslMode>(val.Replace("-", ""), ignoreCase: true); // libpq's verify-full is Npgsql's VerifyFull
            else
                builder[key] = val;
        }
        return builder.ConnectionString;
    }
}
