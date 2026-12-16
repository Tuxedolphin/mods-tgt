namespace Backend.Services.Storage;

/// <summary>Stores one avatar image per user.</summary>
public interface IAvatarStorage
{
    /// <summary>Saves or replaces the user's avatar.</summary>
    /// <exception cref="Exceptions.ExternalServiceException">Storage is unavailable.</exception>
    Task SaveAsync(Guid userId, byte[] webp);

    /// <summary>Deletes the user's avatar. Does nothing if there is none.</summary>
    /// <exception cref="Exceptions.ExternalServiceException">Storage is unavailable.</exception>
    Task DeleteAsync(Guid userId);
}
