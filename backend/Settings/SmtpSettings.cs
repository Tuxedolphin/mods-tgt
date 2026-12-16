namespace Backend.Settings;

/// <summary>
/// The <c>Smtp</c> configuration section. Without a host, emails are only logged, which is
/// allowed in development alone.
/// </summary>
public class SmtpSettings
{
    public string Host { get; set; } = string.Empty;

    /// <summary>587 uses STARTTLS; 465 uses TLS from the first byte.</summary>
    public int Port { get; set; } = 587;
    public string Username { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public string FromAddress { get; set; } = string.Empty;
    public string FromName { get; set; } = "Mod Together";
}
