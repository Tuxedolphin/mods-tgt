using Backend.Exceptions;
using Backend.Settings;
using Microsoft.Extensions.Options;

namespace Backend.Services.Storage;

public class LocalAvatarStorage(IOptions<AppSettings> settings) : IAvatarStorage
{
    public const string FileName = "avatar.webp";

    private readonly string _root = settings.Value.AvatarDirectory;

    public async Task SaveAsync(Guid userId, byte[] webp)
    {
        var directory = Path.Combine(_root, userId.ToString());
        var path = Path.Combine(directory, FileName);
        var temp = $"{path}.{Guid.NewGuid():N}.tmp";

        try
        {
            Directory.CreateDirectory(directory);
            await File.WriteAllBytesAsync(temp, webp);
            File.Move(temp, path, overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            File.Delete(temp);
            throw new ExternalServiceException("Avatar storage is unavailable.", ex);
        }
    }

    public Task DeleteAsync(Guid userId)
    {
        try
        {
            var directory = Path.Combine(_root, userId.ToString());
            if (Directory.Exists(directory))
                Directory.Delete(directory, recursive: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new ExternalServiceException("Avatar storage is unavailable.", ex);
        }

        return Task.CompletedTask;
    }
}
