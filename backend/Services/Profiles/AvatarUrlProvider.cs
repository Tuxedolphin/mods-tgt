using Backend.Models;
using Backend.Services.Storage;
using Backend.Settings;
using Microsoft.Extensions.Options;

namespace Backend.Services.Profiles;

public interface IAvatarUrlProvider
{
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
