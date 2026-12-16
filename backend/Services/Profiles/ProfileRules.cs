namespace Backend.Services.Profiles;

public static class ProfileRules
{
    public const int MinLength = 4;
    public const int MaxLength = 16;

    public const string BasicUsernamePattern = "^[a-zA-Z0-9 _-]+$";

    /// <summary>A Tailwind colour class or DaisyUI theme name, e.g. bg-emerald-400 or winter.</summary>
    public const string StyleTokenPattern = "^[a-z0-9-]{1,32}$";

    public const string DetailedHandlePattern = "^[a-z](?:[a-z0-9]|[_-](?![_-]))*[a-z0-9]$";
}
