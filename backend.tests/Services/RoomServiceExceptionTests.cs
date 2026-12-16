using Backend.Data;
using Backend.DTOs.Mappings;
using Backend.Exceptions;
using Backend.Services.Profiles;
using Backend.Services.Rooms;
using Backend.Services.Timetables;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Shouldly;
using static Backend.Tests.Services.TestData;

namespace Backend.Tests.Services;

[Collection(nameof(ServiceTestCollection))]
public class RoomServiceExceptionTests : IAsyncLifetime
{
    private readonly DatabaseFixture _db;
    private readonly AppDbContext _context;
    private readonly RoomTracker _roomTracker = new();
    private readonly ITimetableService _timetableService = Substitute.For<ITimetableService>();
    private readonly RoomService _service;

    public RoomServiceExceptionTests(DatabaseFixture db)
    {
        _db = db;
        _context = db.CreateContext();

        _service = new RoomService(
            NullLogger<RoomService>.Instance,
            _roomTracker,
            _timetableService,
            Substitute.For<IProfileResponseMapper>(),
            _context
        );
    }

    public async Task InitializeAsync() => await _db.ResetAsync();

    public async Task DisposeAsync() => await _context.DisposeAsync();

    // === CreateOrJoinRoom ===

    [Fact]
    public async Task CreateOrJoinRoomAsync_NonExistentRoom_ThrowsNotFoundException()
    {
        var userId = await _context.SeedProfileAsync();
        const string connectionId = "connection";
        await _service.RegisterConnectionAsync(userId, connectionId);

        await Should.ThrowAsync<NotFoundException>(() =>
            _service.CreateOrJoinRoomAsync(Guid.NewGuid(), userId, connectionId)
        );
    }

    [Fact]
    public async Task RegisterConnectionAsync_NonExistentUser_ThrowsNotFoundException()
    {
        await Should.ThrowAsync<NotFoundException>(() =>
            _service.RegisterConnectionAsync(Guid.NewGuid(), "connection")
        );
    }

    // === HandleLeaveRoom ===

    [Fact]
    public async Task HandleLeaveRoomAsync_CommitFails_LastUserLeaves_RoomStaysOpenWithStagedChanges()
    {
        _timetableService
            .SaveRoomChangesAsync(Arg.Any<Guid>(), Arg.Any<PendingRoomChanges>())
            .Returns(Task.FromException(new DbUpdateException("simulated")));

        var roomId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        const string connectionId = "connection";
        var timetable = MakeTimetable(roomId).ToRoomTimetable();

        _roomTracker.SetRoom(roomId, new RoomInit([], [userId], [timetable]));
        _roomTracker.RegisterConnection(connectionId, userId);
        _roomTracker.MoveConnectionToRoom(connectionId, userId, roomId);
        _roomTracker.AddOrUpdateTimetable(timetable);

        await _service.HandleLeaveRoomAsync(roomId, connectionId);

        _roomTracker.RoomExists(roomId).ShouldBeTrue();
        _roomTracker.TakePendingChanges(roomId)!.Changed.ShouldContain(t => t.Id == timetable.Id);
    }

    // === CommitChangesAsync ===

    [Fact]
    public async Task CommitChangesAsync_UpsertThrowsDbUpdateException_ReturnsFalse()
    {
        _timetableService
            .SaveRoomChangesAsync(Arg.Any<Guid>(), Arg.Any<PendingRoomChanges>())
            .Returns(Task.FromException(new DbUpdateException("simulated")));

        var roomId = Guid.NewGuid();
        _roomTracker.AddRoom(roomId);

        var timetable = MakeTimetable(roomId).ToRoomTimetable();
        _roomTracker.AddOrUpdateTimetable(timetable);

        var result = await _service.CommitChangesAsync(roomId);

        result.ShouldBeFalse();
        _roomTracker.TakePendingChanges(roomId)!.Changed.ShouldContain(t => t.Id == timetable.Id);
    }

    [Fact]
    public async Task CommitChangesAsync_UpsertThrowsInvalidOperationException_ReturnsFalse()
    {
        _timetableService
            .SaveRoomChangesAsync(Arg.Any<Guid>(), Arg.Any<PendingRoomChanges>())
            .Returns(Task.FromException(new InvalidOperationException("simulated")));

        var roomId = Guid.NewGuid();
        _roomTracker.AddRoom(roomId);

        var timetable = MakeTimetable(roomId).ToRoomTimetable();
        _roomTracker.AddOrUpdateTimetable(timetable);

        var result = await _service.CommitChangesAsync(roomId);

        result.ShouldBeFalse();
        _roomTracker.TakePendingChanges(roomId)!.Changed.ShouldContain(t => t.Id == timetable.Id);
    }

    [Fact]
    public async Task CommitChangesAsync_FlushDeleteThrowsDbUpdateException_KeepsDeletedTimetables()
    {
        _timetableService
            .SaveRoomChangesAsync(Arg.Any<Guid>(), Arg.Any<PendingRoomChanges>())
            .Returns(Task.FromException(new DbUpdateException("simulated")));

        var roomId = Guid.NewGuid();
        _roomTracker.AddRoom(roomId);

        var timetable = MakeTimetable(roomId).ToRoomTimetable();
        _roomTracker.AddOrUpdateTimetable(timetable);
        _roomTracker.DeleteTimetable(roomId, timetable.Id);

        var result = await _service.CommitChangesAsync(roomId);

        result.ShouldBeFalse();
        _roomTracker.TakePendingChanges(roomId)!.Deleted.ShouldContain(timetable.Id);
    }

    [Fact]
    public async Task CommitChangesAsync_RawSqliteError_KeepsChanges()
    {
        _timetableService
            .SaveRoomChangesAsync(Arg.Any<Guid>(), Arg.Any<PendingRoomChanges>())
            .Returns(Task.FromException(new Microsoft.Data.Sqlite.SqliteException("database is locked", 5)));

        var roomId = Guid.NewGuid();
        _roomTracker.AddRoom(roomId);
        var timetable = MakeTimetable(roomId).ToRoomTimetable();
        _roomTracker.AddOrUpdateTimetable(timetable);

        (await _service.CommitChangesAsync(roomId)).ShouldBeFalse();

        _roomTracker.TakePendingChanges(roomId)!.Changed.ShouldContain(t => t.Id == timetable.Id);
    }

    [Fact]
    public async Task CreateOrJoinRoomAsync_Forbidden_DoesNotLeaveTheRoomLoaded()
    {
        var ownerId = await _context.SeedProfileAsync();
        var strangerId = await _context.SeedProfileAsync();
        var main = await _context.SeedTimetableAsync(ownerId);
        const string connectionId = "connection";
        await _service.RegisterConnectionAsync(strangerId, connectionId);

        await Should.ThrowAsync<ForbiddenException>(() =>
            _service.CreateOrJoinRoomAsync(main.RoomId, strangerId, connectionId)
        );

        _roomTracker.RoomExists(main.RoomId).ShouldBeFalse();
    }
}
