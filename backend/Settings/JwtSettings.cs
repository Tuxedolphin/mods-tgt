namespace Backend.Settings;

public class JwtSettings
{
    public string SigningKey { get; set; } = string.Empty;
    public string Issuer { get; set; } = "mod-together";
    public string Audience { get; set; } = "authenticated";
    public int AccessTokenMinutes { get; set; } = 60;
    public int RefreshTokenDays { get; set; } = 30;
    public int RefreshTokenReuseSeconds { get; set; } = 10;
}
