using Lantern.Api.Data;
using Npgsql;

namespace Lantern.Api.Tests;

public class PostgresConnectionTests
{
    [Fact]
    public void The_string_from_the_supabase_dashboard_works_unchanged()
    {
        var result = new NpgsqlConnectionStringBuilder(PostgresConnection.Prepare(
            "User Id=postgres.abc;Password=p;Server=aws-0-eu-central-1.pooler.supabase.com;Port=6543;Database=postgres"));

        Assert.Equal(SslMode.Require, result.SslMode);
        Assert.True(result.NoResetOnClose);
        Assert.Equal("postgres.abc", result.Username);
    }

    [Fact]
    public void A_local_database_is_left_alone_and_an_empty_string_stays_empty()
    {
        var result = new NpgsqlConnectionStringBuilder(PostgresConnection.Prepare("Host=localhost;Database=lantern;Username=postgres"));

        Assert.NotEqual(SslMode.Require, result.SslMode);
        Assert.False(result.NoResetOnClose);
        Assert.Equal("", PostgresConnection.Prepare(""));
    }
}
