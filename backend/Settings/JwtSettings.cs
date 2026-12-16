namespace Backend.Settings;

/// <summary>The <c>Jwt</c> configuration section.</summary>
public class JwtSettings
{
    /// <summary>
    /// HMAC-SHA256 key, at least 32 bytes. Changing it signs everyone out. Development generates
    /// one per run when it is empty.
    /// </summary>
    public string SigningKey { get; set; } = string.Empty;
    public string Issuer { get; set; } = "mod-together";
    public string Audience { get; set; } = "authenticated";
    public int AccessTokenMinutes { get; set; } = 60;
    public int RefreshTokenDays { get; set; } = 30;

    /// <summary>
    /// How long a just-rotated refresh token is still accepted, so tabs refreshing together do
    /// not look like token theft.
    /// </summary>
    public int RefreshTokenReuseSeconds { get; set; } = 10;
}
