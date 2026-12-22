using Lantern.Api.Data;
using Npgsql;

namespace Lantern.Api.Tests;

public class PostgresConnectionTests
{
    [Fact]
    public void A_supabase_link_becomes_a_connection_string_with_tls()
    {
        var result = new NpgsqlConnectionStringBuilder(PostgresConnection.Normalize(
            "postgresql://postgres.abcdefgh:p%40ss%3Aw%2Frd@aws-1-eu-central-1.pooler.supabase.com:5432/postgres"));

        Assert.Equal("aws-1-eu-central-1.pooler.supabase.com", result.Host);
        Assert.Equal(5432, result.Port);
        Assert.Equal("postgres", result.Database);
        Assert.Equal("postgres.abcdefgh", result.Username);
        Assert.Equal("p@ss:w/rd", result.Password);
        Assert.Equal(SslMode.Require, result.SslMode);
    }

    [Fact]
    public void Options_in_the_link_are_kept()
    {
        var result = new NpgsqlConnectionStringBuilder(PostgresConnection.Normalize("postgres://u:p@db.example.com:6543/app?sslmode=verify-full&Maximum%20Pool%20Size=5"));
        Assert.Equal(6543, result.Port);
        Assert.Equal("app", result.Database);
        Assert.Equal(SslMode.VerifyFull, result.SslMode);
        Assert.Equal(5, result.MaxPoolSize);
    }

    [Fact]
    public void A_normal_connection_string_is_left_alone()
    {
        const string value = "Host=127.0.0.1;Port=5433;Database=lantern;Username=lantern;Password=x";
        Assert.Equal(value, PostgresConnection.Normalize(value));
        Assert.Equal("", PostgresConnection.Normalize(null));
    }
}
