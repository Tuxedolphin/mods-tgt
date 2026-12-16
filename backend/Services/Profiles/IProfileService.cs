using Backend.DTOs;

namespace Backend.Services.Profiles;

/// <summary>Reads and changes the signed-in user's profile, handle, avatar and preferences.</summary>
public interface IProfileService
{
    /// <exception cref="Exceptions.NotFoundException">The user has no profile.</exception>
    Task<ProfileResponse> GetUserProfileAsync(Guid userId);

    /// <summary>
    /// Checks whether <paramref name="handle"/> is well formed and free. The user's own current
    /// handle counts as free.
    /// </summary>
    Task<HandleAvailabilityResponse> CheckHandleAvailabilityAsync(Guid userId, string handle);

    /// <exception cref="Exceptions.BadRequestException">The username or handle is invalid.</exception>
    /// <exception cref="Exceptions.ConflictException">The handle is taken.</exception>
    /// <exception cref="Exceptions.NotFoundException">The user has no profile.</exception>
    Task UpdateUserProfileAsync(Guid userId, UpdateProfileRequest request);

    /// <summary>
    /// Deletes the account, its profile, every timetable it owns and every room it created, then
    /// drops it from open rooms and removes its avatar.
    /// </summary>
    Task DeleteUserProfileAsync(Guid userId);

    /// <summary>
    /// Replaces the avatar with <paramref name="stream"/>, which must hold a square image of at
    /// most <see cref="ProfileService.MaxAvatarSourceSize"/> pixels a side. It is stored as a
    /// <see cref="ProfileService.AvatarSize"/>px WebP.
    /// </summary>
    /// <exception cref="Exceptions.BadRequestException">The image is invalid.</exception>
    Task<ProfileResponse> UpsertUserAvatarAsync(Guid userId, Stream stream);

    /// <summary>Removes the avatar. Does nothing if there is none.</summary>
    Task DeleteUserAvatarAsync(Guid userId);

    Task UpdateUserCustomisationAsync(Guid userId, UpdateProfileCustomisationRequest request);
}
