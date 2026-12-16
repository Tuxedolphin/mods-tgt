namespace Backend.Settings;

/// <summary>The <c>App</c> configuration section.</summary>
public class AppSettings
{
    /// <summary>
    /// Holds the database, avatars, data protection keys and backups. Must sit outside the
    /// deploy directory, which is replaced on every release.
    /// </summary>
    public string DataDirectory { get; set; } = string.Empty;

    /// <summary>Public base URL of this API, used in email links and avatar URLs.</summary>
    public string PublicApiUrl { get; set; } = string.Empty;

    /// <summary>Public base URL of the web app, used for CORS and redirects.</summary>
    public string FrontendUrl { get; set; } = string.Empty;

    /// <summary>Per-IP budget for sign-in, sign-up and password endpoints.</summary>
    public int AuthRequestsPerMinute { get; set; } = 20;

    /// <summary>Minimum gap between two auth emails of the same kind to one account.</summary>
    public int AuthEmailCooldownSeconds { get; set; } = 60;

    public string DatabasePath => Path.Combine(DataDirectory, "mod-together.db");
    public string AvatarDirectory => Path.Combine(DataDirectory, "avatars");
    public string KeyDirectory => Path.Combine(DataDirectory, "keys");
    public string BackupDirectory => Path.Combine(DataDirectory, "backups");
}
