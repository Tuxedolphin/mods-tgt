using Backend.Models;
using Backend.Services.Storage;
using Backend.Settings;
using Microsoft.Extensions.Options;

namespace Backend.Services.Profiles;

/// <summary>
/// Builds public avatar URLs. The upload time is added as a version so browsers and Cloudflare
/// can cache each image indefinitely and still pick up a new one at once.
/// </summary>
public interface IAvatarUrlProvider
{
    /// <returns>The URL, or null when the user has no avatar.</returns>
    string? GetAvatarUrl(Profile profile);
}

public sealed class AvatarUrlProvider(IOptions<AppSettings> settings) : IAvatarUrlProvider
{
    public const string RequestPath = "/avatars";

    private readonly string _baseUrl = settings.Value.PublicApiUrl.TrimEnd('/');

    public string? GetAvatarUrl(Profile profile) =>
        profile.AvatarUpdatedAt is { } updatedAt
            ? $"{_baseUrl}{RequestPath}/{profile.Id}/{LocalAvatarStorage.FileName}?v={updatedAt.Ticks}"
            : null;
}
