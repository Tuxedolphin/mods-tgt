namespace Backend.Settings;

public class AppSettings
{
    public string DataDirectory { get; set; } = string.Empty;
    public string PublicApiUrl { get; set; } = string.Empty;
    public string FrontendUrl { get; set; } = string.Empty;
    public int AuthRequestsPerMinute { get; set; } = 20;
    public int AuthEmailCooldownSeconds { get; set; } = 60;

    public string DatabasePath => Path.Combine(DataDirectory, "mod-together.db");
    public string AvatarDirectory => Path.Combine(DataDirectory, "avatars");
    public string KeyDirectory => Path.Combine(DataDirectory, "keys");
    public string BackupDirectory => Path.Combine(DataDirectory, "backups");
}
