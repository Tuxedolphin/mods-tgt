using Backend.Data;
using Backend.DTOs;
using Backend.DTOs.Mappings;
using Backend.Exceptions;
using Backend.Models;
using Backend.Services.Rooms;
using Backend.Services.Storage;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using SkiaSharp;

namespace Backend.Services.Profiles;

public partial class ProfileService(
    AppDbContext context,
    IAvatarStorage avatarStorage,
    UserManager<AppUser> userManager,
    IProfileResponseMapper profileResponseMapper,
    IRoomTracker roomTracker,
    ILogger<ProfileService> logger
) : IProfileService
{
    public const int AvatarSize = 256;
    public const int MaxAvatarSourceSize = 4096;
    public const long MaxAvatarUploadBytes = 5 * 1024 * 1024;

    private const int SqliteConstraintError = 19;

    private readonly AppDbContext _context = context;
    private readonly IAvatarStorage _avatarStorage = avatarStorage;
    private readonly UserManager<AppUser> _userManager = userManager;
    private readonly IProfileResponseMapper _profileResponseMapper = profileResponseMapper;
    private readonly IRoomTracker _roomTracker = roomTracker;
    private readonly ILogger<ProfileService> _logger = logger;

    public async Task<ProfileResponse> GetUserProfileAsync(Guid userId)
    {
        var profile =
            await _context.Profiles.AsNoTracking().FirstOrDefaultAsync(p => p.Id == userId)
            ?? throw new NotFoundException("User not found.");

        return _profileResponseMapper.ToResponse(profile);
    }

    public async Task<HandleAvailabilityResponse> CheckHandleAvailabilityAsync(
        Guid userId,
        string handle
    )
    {
        var normalizedHandle = ProfileHandleValidator.Normalize(handle);
        var formatError = ProfileHandleValidator.GetFormatError(normalizedHandle);
        if (formatError is not null)
            return new HandleAvailabilityResponse(false, formatError);

        var isTaken = await _context.Profiles.AnyAsync(p =>
            p.Handle == normalizedHandle && p.Id != userId
        );

        return new HandleAvailabilityResponse(
            Available: !isTaken,
            Reason: isTaken ? HandleUnavailableReason.Taken : null
        );
    }

    public async Task UpdateUserProfileAsync(Guid userId, UpdateProfileRequest updatedProfile)
    {
        var username = updatedProfile.Username.Trim();
        if (username.Length < ProfileRules.MinLength)
        {
            throw new BadRequestException(
                $"Username must be at least {ProfileRules.MinLength} characters long."
            );
        }

        var handle = ProfileHandleValidator.Normalize(updatedProfile.Handle);
        var availability = await CheckHandleAvailabilityAsync(userId, handle);
        if (availability.Reason is { } reason)
            throw HandleUnavailable(reason);

        int rows;
        try
        {
            rows = await _context
                .Profiles.Where(p => p.Id == userId)
                .ExecuteUpdateAsync(setters =>
                    setters
                        .SetProperty(p => p.Username, username)
                        .SetProperty(p => p.Handle, handle)
                );
        }
        catch (SqliteException ex) when (ex.SqliteErrorCode == SqliteConstraintError)
        {
            // Someone claimed the handle between the availability check and the update
            throw HandleUnavailable(HandleUnavailableReason.Taken);
        }

        if (rows == 0)
            throw new NotFoundException("User not found.");
    }

    public async Task DeleteUserProfileAsync(Guid userId)
    {
        var profile =
            await _context.Profiles.FindAsync(userId)
            ?? throw new NotFoundException("User not found.");

        var user =
            await _userManager.FindByIdAsync(userId.ToString())
            ?? throw new NotFoundException("User not found.");

        await using (var transaction = await _context.Database.BeginTransactionAsync())
        {
            var ownedRoomIds = _context
                .Timetables.Where(t => t.UserId == userId && t.Id == t.RoomId)
                .Select(t => t.Id);
            await _context.Rooms.Where(r => ownedRoomIds.Contains(r.Id)).ExecuteDeleteAsync();

            var result = await _userManager.DeleteAsync(user);
            if (!result.Succeeded)
                throw new ExternalServiceException($"Failed to delete user {userId}.");

            await transaction.CommitAsync();
        }

        _roomTracker.ForgetUser(userId);

        if (profile.AvatarUpdatedAt is null)
            return;

        try
        {
            await _avatarStorage.DeleteAsync(userId);
        }
        catch (ExternalServiceException ex)
        {
            LogAvatarCleanupFailed(_logger, ex, userId);
        }
    }

    public async Task<ProfileResponse> UpsertUserAvatarAsync(Guid userId, Stream stream)
    {
        var profile =
            await _context.Profiles.FindAsync(userId)
            ?? throw new NotFoundException("User not found.");

        var webp = EncodeAvatar(stream);
        await _avatarStorage.SaveAsync(userId, webp);

        profile.AvatarUpdatedAt = DateTime.UtcNow;
        await _context.SaveChangesAsync();

        return _profileResponseMapper.ToResponse(profile);
    }

    public async Task DeleteUserAvatarAsync(Guid userId)
    {
        var profile =
            await _context.Profiles.FindAsync(userId)
            ?? throw new NotFoundException("User not found.");

        if (profile.AvatarUpdatedAt is null)
            return;

        await _avatarStorage.DeleteAsync(userId);

        profile.AvatarUpdatedAt = null;
        await _context.SaveChangesAsync();
    }

    public async Task UpdateUserCustomisationAsync(
        Guid userId,
        UpdateProfileCustomisationRequest request
    )
    {
        var rows = await _context
            .Profiles.Where(p => p.Id == userId)
            .ExecuteUpdateAsync(setters =>
                setters
                    .SetProperty(p => p.Colour, request.Colour)
                    .SetProperty(p => p.DefaultTheme, request.DefaultTheme)
            );

        if (rows == 0)
            throw new NotFoundException("User not found.");
    }

    private static byte[] EncodeAvatar(Stream stream)
    {
        // Read the header first so a small file that claims huge dimensions is rejected before
        // anything is allocated for its pixels.
        using var codec =
            SKCodec.Create(stream)
            ?? throw new BadRequestException("Invalid or unsupported image format.");

        var info = codec.Info;
        if (info.Width != info.Height)
            throw new BadRequestException("Image must be square.");

        if (info.Width > MaxAvatarSourceSize)
        {
            throw new BadRequestException(
                $"Image must be at most {MaxAvatarSourceSize}x{MaxAvatarSourceSize} pixels."
            );
        }

        using var bitmap =
            SKBitmap.Decode(codec)
            ?? throw new BadRequestException("Invalid or unsupported image format.");
        using var resized = bitmap.Resize(
            new SKImageInfo(AvatarSize, AvatarSize),
            new SKSamplingOptions(SKCubicResampler.Mitchell)
        );
        using var image = SKImage.FromBitmap(resized);
        using var encoded = image.Encode(SKEncodedImageFormat.Webp, 75);

        return encoded.ToArray();
    }

    private static Exception HandleUnavailable(HandleUnavailableReason reason) =>
        reason switch
        {
            HandleUnavailableReason.Taken => new ConflictException("That handle is already taken."),
            HandleUnavailableReason.Reserved => new BadRequestException(
                "That handle is reserved."
            ),
            HandleUnavailableReason.TooShort => new BadRequestException(
                $"Handle must be at least {ProfileRules.MinLength} characters long."
            ),
            HandleUnavailableReason.TooLong => new BadRequestException(
                $"Handle must be at most {ProfileRules.MaxLength} characters long."
            ),
            _ => new BadRequestException(
                "Handle must start with a letter, end with a letter or number, and use only lowercase letters, numbers, and single dashes or underscores."
            ),
        };

    [LoggerMessage(
        EventId = 4001,
        Level = LogLevel.Warning,
        Message = "Could not delete the avatar of deleted user {UserId}"
    )]
    private static partial void LogAvatarCleanupFailed(
        ILogger logger,
        Exception exception,
        Guid userId
    );
}
