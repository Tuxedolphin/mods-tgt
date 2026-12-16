using Backend.Data;
using Backend.DTOs;
using Backend.DTOs.Mappings;
using Backend.Exceptions;
using Backend.Services.Profiles;
using Backend.Services.Rooms;
using Backend.Services.Storage;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using SkiaSharp;
using Shouldly;

namespace Backend.Tests.Services;

[Collection(nameof(ServiceTestCollection))]
public class ProfileServiceTests : IAsyncLifetime
{
    private readonly DatabaseFixture _db;
    private readonly AppDbContext _context;
    private readonly ProfileService _service;
    private readonly IAvatarStorage _avatarStorage = Substitute.For<IAvatarStorage>();

    public ProfileServiceTests(DatabaseFixture db)
    {
        _db = db;
        _context = db.CreateContext();
        _service = new ProfileService(
            _context,
            _avatarStorage,
            null!,
            Substitute.For<IProfileResponseMapper>(),
            new RoomTracker(),
            NullLogger<ProfileService>.Instance
        );
    }

    public async Task InitializeAsync() => await _db.ResetAsync();

    public async Task DisposeAsync() => await _context.DisposeAsync();

    [Fact]
    public async Task CheckHandleAvailability_InvalidHandle_ReturnsFormatReason()
    {
        var result = await _service.CheckHandleAvailabilityAsync(
            Guid.NewGuid(),
            "invalid--handle"
        );

        result.ShouldBe(
            new HandleAvailabilityResponse(false, HandleUnavailableReason.InvalidFormat)
        );
    }

    [Fact]
    public async Task CheckHandleAvailability_HandleUsedByAnotherUser_ReturnsTaken()
    {
        await _context.SeedProfileAsync(handle: "existing-handle");

        var result = await _service.CheckHandleAvailabilityAsync(
            Guid.NewGuid(),
            " Existing-Handle "
        );

        result.ShouldBe(new HandleAvailabilityResponse(false, HandleUnavailableReason.Taken));
    }

    [Fact]
    public async Task CheckHandleAvailability_CurrentUsersHandle_ReturnsAvailable()
    {
        var userId = await _context.SeedProfileAsync(handle: "current-handle");

        var result = await _service.CheckHandleAvailabilityAsync(userId, "current-handle");

        result.ShouldBe(new HandleAvailabilityResponse(true, null));
    }

    // === UpdateUserProfileAsync ===

    [Fact]
    public async Task UpdateUserProfileAsync_HandleTaken_ThrowsConflict()
    {
        await _context.SeedProfileAsync(handle: "taken-handle");
        var userId = await _context.SeedProfileAsync(handle: "mine");

        await Should.ThrowAsync<ConflictException>(() =>
            _service.UpdateUserProfileAsync(
                userId,
                new UpdateProfileRequest { Username = "Someone", Handle = "taken-handle" }
            )
        );
    }

    [Fact]
    public async Task UpdateUserProfileAsync_UsernameTooShortOnceTrimmed_ThrowsBadRequest()
    {
        var userId = await _context.SeedProfileAsync(handle: "mine");

        await Should.ThrowAsync<BadRequestException>(() =>
            _service.UpdateUserProfileAsync(
                userId,
                new UpdateProfileRequest { Username = "  ab  ", Handle = "mine" }
            )
        );
    }

    [Fact]
    public async Task UpdateUserCustomisationAsync_UnknownUser_ThrowsNotFound()
    {
        await Should.ThrowAsync<NotFoundException>(() =>
            _service.UpdateUserCustomisationAsync(
                Guid.NewGuid(),
                new UpdateProfileCustomisationRequest { Colour = "bg-red-400", DefaultTheme = "nord" }
            )
        );
    }

    // === UpsertUserAvatarAsync ===

    [Fact]
    public async Task UpsertUserAvatarAsync_SquareImage_SavesResizedWebp()
    {
        var userId = await _context.SeedProfileAsync();
        using var stream = new MemoryStream(Png(300, 300));

        await _service.UpsertUserAvatarAsync(userId, stream);

        await _avatarStorage
            .Received(1)
            .SaveAsync(
                userId,
                Arg.Is<byte[]>(webp =>
                    SKBitmap.Decode(webp).Width == ProfileService.AvatarSize
                )
            );
    }

    [Fact]
    public async Task UpsertUserAvatarAsync_NotSquare_ThrowsBadRequest()
    {
        var userId = await _context.SeedProfileAsync();
        using var stream = new MemoryStream(Png(300, 200));

        await Should.ThrowAsync<BadRequestException>(() =>
            _service.UpsertUserAvatarAsync(userId, stream)
        );
    }

    [Fact]
    public async Task UpsertUserAvatarAsync_HeaderClaimsHugeImage_IsRejectedBeforeDecoding()
    {
        var userId = await _context.SeedProfileAsync();
        using var stream = new MemoryStream(WithPngSize(Png(1, 1), 50_000, 50_000));

        var ex = await Should.ThrowAsync<BadRequestException>(() =>
            _service.UpsertUserAvatarAsync(userId, stream)
        );
        ex.Message.ShouldContain("at most");
        await _avatarStorage.DidNotReceiveWithAnyArgs().SaveAsync(default, default!);
    }

    private static byte[] Png(int width, int height)
    {
        using var bitmap = new SKBitmap(width, height);
        bitmap.Erase(SKColors.Teal);
        using var image = SKImage.FromBitmap(bitmap);
        return image.Encode(SKEncodedImageFormat.Png, 100).ToArray();
    }

    // Rewrites the IHDR chunk so the file claims a size it does not have, the shape of a
    // decompression bomb, without allocating one.
    private static byte[] WithPngSize(byte[] png, int width, int height)
    {
        const int ihdrType = 12;
        const int ihdrData = 16;
        System.Buffers.Binary.BinaryPrimitives.WriteInt32BigEndian(png.AsSpan(ihdrData), width);
        System.Buffers.Binary.BinaryPrimitives.WriteInt32BigEndian(png.AsSpan(ihdrData + 4), height);
        var crc = Crc32(png.AsSpan(ihdrType, 4 + 13));
        System.Buffers.Binary.BinaryPrimitives.WriteUInt32BigEndian(png.AsSpan(ihdrData + 13), crc);
        return png;
    }

    private static uint Crc32(ReadOnlySpan<byte> data)
    {
        var crc = 0xFFFFFFFFu;
        foreach (var b in data)
        {
            crc ^= b;
            for (var i = 0; i < 8; i++)
                crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB88320u : crc >> 1;
        }

        return ~crc;
    }
}
