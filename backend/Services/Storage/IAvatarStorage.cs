namespace Backend.Services.Storage;

public interface IAvatarStorage
{
    Task SaveAsync(Guid userId, byte[] webp);
    Task DeleteAsync(Guid userId);
}
