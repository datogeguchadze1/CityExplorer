namespace Lantern.Api.Auth;

public sealed class JwtOptions
{
    public const int MinKeyBytes = 32; // HS256 needs a key of at least 256 bits

    public string Issuer { get; set; } = "lantern-api";
    public string Audience { get; set; } = "lantern-app";
    public int ExpiryDays { get; set; } = 7;

    /// <summary>Signing key. Never commit it: in development use `dotnet user-secrets set "Jwt:Key" ...`.</summary>
    public string Key { get; set; } = "";
}
