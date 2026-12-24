using Backend.Data;
using Backend.DTOs;
using Backend.DTOs.Mappings;
using Backend.Exceptions;
using Backend.Models;
using Backend.Services.Rooms;
using Backend.Services.Timetables;
using Backend.Tests.TestDoubles;
using Shouldly;

namespace Backend.Tests.Services;

[Collection(nameof(ServiceTestCollection))]
public class TimetableServiceTests : IAsyncLifetime
{
    private readonly DatabaseFixture _db;
    private readonly AppDbContext _context;
    private readonly TimetableService _service;
    private readonly RoomTracker _roomTracker = new();

    public TimetableServiceTests(DatabaseFixture db)
    {
        _db = db;
        _context = db.CreateContext();
        _service = new TimetableService(
            _context,
            _roomTracker,
            new ProfileResponseMapper(new TestAvatarUrlProvider())
        );
    }

    public async Task DisposeAsync() => await _context.DisposeAsync();

    public async Task InitializeAsync() => await _db.ResetAsync();

    // === Tests ===

    // === CreateTimetableAsync ===

    [Fact]
    public async Task CreateTimetableAsync_NewTimetable_CreatesTimetableRow()
    {
        var userId = await _context.SeedProfileAsync();
        var metaData = CreateMetaData();
        var request = CreateRequest(metaData);

        var timetable = await _service.CreateTimetableAsync(request, userId);

        _context.ChangeTracker.Clear();
        var saved = await _context.Timetables.FindAsync(timetable.Id);

        _context.ChangeTracker.Clear();

        saved.ShouldNotBeNull();
        saved.Name.ShouldBe(request.Name);
        saved.Semester.ShouldBe(request.Semester);
        saved.AcademicYear.ShouldBe(request.AcademicYear);
        saved.MetaData.ShouldBe(metaData);
    }

    [Fact]
    public async Task CreateTimetableAsync_NewTimetable_CreatesRoomRowWithSameId()
    {
        var userId = await _context.SeedProfileAsync();
        var timetable = await _service.CreateTimetableAsync(CreateRequest(), userId);

        _context.ChangeTracker.Clear();

        var saved = await _context.Rooms.FindAsync(timetable.Id);

        _context.ChangeTracker.Clear();
        saved.ShouldNotBeNull();
    }

    [Fact]
    public async Task CreateTimetableAsync_NewTimetable_ReturnsCorrectResponse()
    {
        var userId = await _context.SeedProfileAsync();
        var metaData = CreateMetaData();
        var request = CreateRequest(metaData);

        var timetable = await _service.CreateTimetableAsync(request, userId);

        _context.ChangeTracker.Clear();

        timetable.Name.ShouldBe(request.Name);
        timetable.Semester.ShouldBe(request.Semester);
        timetable.AcademicYear.ShouldBe(request.AcademicYear);
        timetable.MetaData.ShouldBe(metaData);
    }

    // === DeleteTimetableAsync ===

    [Fact]
    public async Task DeleteTimetableAsync_ExistingTimetable_RemovesTimetableRow()
    {
        var userId = await _context.SeedProfileAsync();
        var metaData = CreateMetaData();
        var timetable = await _context.SeedTimetableAsync(userId, metaData);

        await _service.DeleteTimetableAsync(timetable.Id, userId);

        _context.ChangeTracker.Clear();

        var result = await _context.Timetables.FindAsync(timetable.Id);

        result.ShouldBeNull();
    }

    [Fact]
    public async Task DeleteTimetableAsync_MainTimetable_AlsoRemovesRoom()
    {
        var userId = await _context.SeedProfileAsync();
        var timetable = await _context.SeedTimetableAsync(userId);

        await _service.DeleteTimetableAsync(timetable.Id, userId);

        _context.ChangeTracker.Clear();
        var room = await _context.Rooms.FindAsync(timetable.RoomId);

        room.ShouldBeNull();
    }

    [Fact]
    public async Task DeleteTimetableAsync_NonMainTimetable_DoesNotRemoveRoom()
    {
        var userId = await _context.SeedProfileAsync();
        var mainTimetable = await _context.SeedTimetableAsync(userId);

        var nonMainId = Guid.NewGuid();
        var nonMainTimetable = await _context.SeedTimetableAsync(
            userId,
            timetableId: nonMainId,
            roomId: mainTimetable.RoomId
        );

        await _service.DeleteTimetableAsync(nonMainTimetable.Id, userId);

        _context.ChangeTracker.Clear();
        var room = await _context.Rooms.FindAsync(mainTimetable.RoomId);

        room.ShouldNotBeNull();
    }

    [Fact]
    public async Task DeleteTimetableAsync_NonExistingTimetable_ThrowsNotFoundException()
    {
        var userId = await _context.SeedProfileAsync();
        var metaData = CreateMetaData();
        await _context.SeedTimetableAsync(userId, metaData);

        await Should.ThrowAsync<NotFoundException>(() =>
            _service.DeleteTimetableAsync(Guid.NewGuid(), userId)
        );
    }

    [Fact]
    public async Task DeleteTimetableAsync_WrongUser_ThrowsNotFoundException()
    {
        var userId = await _context.SeedProfileAsync();
        var metaData = CreateMetaData();
        var timetable = await _context.SeedTimetableAsync(userId, metaData);

        await Should.ThrowAsync<NotFoundException>(() =>
            _service.DeleteTimetableAsync(timetable.Id, Guid.NewGuid())
        );
    }

    // === SaveRoomChangesAsync ===

    [Fact]
    public async Task SaveRoomChangesAsync_DeletesOnlyNonMainTimetablesOfThatRoom()
    {
        var userId = await _context.SeedProfileAsync();
        var main = await _context.SeedTimetableAsync(userId);
        var copy = await _context.SeedTimetableAsync(userId, null, null, main.RoomId);
        var elsewhere = await _context.SeedTimetableAsync(userId, null, null, await _context.SeedRoomAsync());

        await _service.SaveRoomChangesAsync(
            main.RoomId,
            new PendingRoomChanges([], [main.Id, copy.Id, elsewhere.Id])
        );

        _context.ChangeTracker.Clear();
        (await _context.Timetables.FindAsync(copy.Id)).ShouldBeNull();
        (await _context.Timetables.FindAsync(main.Id)).ShouldNotBeNull();
        (await _context.Timetables.FindAsync(elsewhere.Id)).ShouldNotBeNull();
    }

    [Fact]
    public async Task SaveRoomChangesAsync_InsertsNewAndUpdatesExisting()
    {
        var userId = await _context.SeedProfileAsync();
        var main = await _context.SeedTimetableAsync(userId);
        var added = CreateTimetable(roomId: main.RoomId, userId: userId, name: "Added").ToRoomTimetable();
        var updatedMetaData = CreateMetaData(1, "CS3230", "LEC", "#0000FF");
        var updated = main.ToRoomTimetable() with
        {
            Name = "Updated",
            Semester = 2,
            AcademicYear = "2025-2026",
            MetaData = updatedMetaData,
        };

        await _service.SaveRoomChangesAsync(main.RoomId, new PendingRoomChanges([added, updated], []));

        _context.ChangeTracker.Clear();
        (await _context.Timetables.FindAsync(added.Id))!.Name.ShouldBe("Added");
        var saved = (await _context.Timetables.FindAsync(main.Id))!;
        saved.Name.ShouldBe("Updated");
        saved.Semester.ShouldBe(2);
        saved.AcademicYear.ShouldBe("2025-2026");
        saved.MetaData.ShouldBe(updatedMetaData);
    }

    // === Writes while the room is open ===

    [Fact]
    public async Task UpdateTimetableAsync_RoomOpen_SavesNowAndUpdatesTheOpenRoom()
    {
        var userId = await _context.SeedProfileAsync();
        var main = await _context.SeedTimetableAsync(userId);
        _roomTracker.SetRoom(main.RoomId, new RoomInit([], [], [main.ToRoomTimetable()]));

        await _service.UpdateTimetableAsync(
            main.Id,
            new UpdateTimetableRequest { Name = "Renamed", MetaData = [] },
            userId
        );

        _roomTracker.GetTimetableById(main.RoomId, main.Id)!.Name.ShouldBe("Renamed");
        _context.ChangeTracker.Clear();
        (await _context.Timetables.FindAsync(main.Id))!.Name.ShouldBe("Renamed");
    }

    [Fact]
    public async Task UpdateTimetableAsync_RoomOpen_ReturnsTheRoomSoItCanBeNotified()
    {
        var userId = await _context.SeedProfileAsync();
        var main = await _context.SeedTimetableAsync(userId);
        _roomTracker.SetRoom(main.RoomId, new RoomInit([], [], [main.ToRoomTimetable()]));

        var roomId = await _service.UpdateTimetableAsync(
            main.Id,
            new UpdateTimetableRequest { Name = "Renamed" },
            userId
        );

        roomId.ShouldBe(main.RoomId);
    }

    [Fact]
    public async Task UpdateTimetableAsync_NameOnlyInOpenRoom_KeepsModulesInRoomAndDatabase()
    {
        var userId = await _context.SeedProfileAsync();
        var metaData = CreateMetaData(2, "CS2030", "TUT", "bg-sky-400");
        var main = await _context.SeedTimetableAsync(userId, metaData);
        _roomTracker.SetRoom(main.RoomId, new RoomInit([], [], [main.ToRoomTimetable()]));

        await _service.UpdateTimetableAsync(
            main.Id,
            new UpdateTimetableRequest { Name = "Renamed" },
            userId
        );

        _roomTracker.GetTimetableById(main.RoomId, main.Id)!.MetaData.ShouldBe(metaData);
        _context.ChangeTracker.Clear();
        (await _context.Timetables.FindAsync(main.Id))!.MetaData.ShouldBe(metaData);
    }

    [Fact]
    public async Task DeleteTimetableAsync_CopyInOpenRoom_DeletesNowAndFromTheRoom()
    {
        var userId = await _context.SeedProfileAsync();
        var main = await _context.SeedTimetableAsync(userId);
        var copy = await _context.SeedTimetableAsync(userId, null, null, main.RoomId);
        _roomTracker.SetRoom(
            main.RoomId,
            new RoomInit([], [], [main.ToRoomTimetable(), copy.ToRoomTimetable()])
        );

        await _service.DeleteTimetableAsync(copy.Id, userId);

        _roomTracker.GetTimetableById(main.RoomId, copy.Id).ShouldBeNull();
        _context.ChangeTracker.Clear();
        (await _context.Timetables.FindAsync(copy.Id)).ShouldBeNull();
    }

    [Fact]
    public async Task DeleteTimetableAsync_MainTimetableOfOpenRoom_DropsTheRoom()
    {
        var userId = await _context.SeedProfileAsync();
        var main = await _context.SeedTimetableAsync(userId);
        _roomTracker.SetRoom(main.RoomId, new RoomInit([], [], [main.ToRoomTimetable()]));

        await _service.DeleteTimetableAsync(main.Id, userId);

        _roomTracker.RoomExists(main.RoomId).ShouldBeFalse();
        _context.ChangeTracker.Clear();
        (await _context.Rooms.FindAsync(main.RoomId)).ShouldBeNull();
    }

    // === GetTimetableByIdAsync ===

    [Fact]
    public async Task GetTimetableByIdAsync_GetExistingTimetable_ReturnsCorrectResponse()
    {
        var userId = await _context.SeedProfileAsync();
        var metaData = CreateMetaData();
        var timetable = await _context.SeedTimetableAsync(userId, metaData);

        var response = await _service.GetTimetableByIdAsync(timetable.Id, userId);

        response.Id.ShouldBe(timetable.Id);
        response.Name.ShouldBe(timetable.Name);
        response.MetaData.ShouldBe(metaData);
    }

    [Fact]
    public async Task GetTimetableByIdAsync_NonExistingTimetable_ThrowsNotFoundException()
    {
        await Should.ThrowAsync<NotFoundException>(() =>
            _service.GetTimetableByIdAsync(Guid.NewGuid(), Guid.NewGuid())
        );
    }

    [Fact]
    public async Task GetTimetableByIdAsync_GetDifferentUserTimetable_ThrowsNotFoundException()
    {
        var userId = await _context.SeedProfileAsync();
        var metaData = CreateMetaData();
        var timetable = await _context.SeedTimetableAsync(userId, metaData);

        await Should.ThrowAsync<NotFoundException>(() =>
            _service.GetTimetableByIdAsync(timetable.Id, Guid.NewGuid())
        );
    }

    // === GetTimetablesAsync ===

    [Fact]
    public async Task GetTimetablesAsync_ReturnsAllUserMainTimetables()
    {
        var userId = await _context.SeedProfileAsync();
        var first = await _context.SeedTimetableAsync(userId);
        var second = await _context.SeedTimetableAsync(userId);

        var result = await _service.GetTimetablesAsync(userId);

        result.Count.ShouldBe(2);
        result.Select(t => t.Id).ShouldContain(first.Id);
        result.Select(t => t.Id).ShouldContain(second.Id);
    }

    [Fact]
    public async Task GetTimetablesAsync_NoTimetables_ReturnsEmptyList()
    {
        var userId = await _context.SeedProfileAsync();

        var result = await _service.GetTimetablesAsync(userId);
        result.ShouldBeEmpty();
    }

    [Fact]
    public async Task GetTimetablesAsync_WithOtherUserTimetables_DoesNotReturnThem()
    {
        var userId = await _context.SeedProfileAsync();
        var otherUserId = await _context.SeedProfileAsync();

        await _context.SeedTimetableAsync(otherUserId);

        var result = await _service.GetTimetablesAsync(userId);

        result.ShouldBeEmpty();
    }

    [Fact]
    public async Task GetTimetablesAsync_WithNonMainTimetable_DoesNotReturnIt()
    {
        var userId = await _context.SeedProfileAsync();
        var mainTimetable = await _context.SeedTimetableAsync(userId);

        _context.Timetables.Add(
            CreateTimetable(roomId: mainTimetable.RoomId, userId: userId, name: "Non-main")
        );
        await _context.SaveChangesAsync();

        _context.ChangeTracker.Clear();

        var result = await _service.GetTimetablesAsync(userId);

        result.Count.ShouldBe(1);
        result[0].Id.ShouldBe(mainTimetable.Id);
    }

    [Fact]
    public async Task GetTimetablesAsync_RoomOpen_ReturnsItsUnsavedEdits()
    {
        var ownerId = await _context.SeedProfileAsync();
        var friendId = await _context.SeedProfileAsync();
        var main = await _context.SeedTimetableAsync(ownerId);
        var unsavedCopy = CreateTimetable(roomId: main.RoomId, userId: friendId, name: "Copy");
        _roomTracker.SetRoom(
            main.RoomId,
            new RoomInit(
                [],
                [],
                [main.ToRoomTimetable() with { Name = "Edited" }, unsavedCopy.ToRoomTimetable()]
            )
        );

        var overview = (await _service.GetTimetablesAsync(ownerId)).ShouldHaveSingleItem();

        overview.Name.ShouldBe("Edited");
        overview.Timetables.Select(t => t.Profile.UserId).ShouldBe([ownerId, friendId]);
    }

    // === GetSharedTimetablesAsync ===

    [Fact]
    public async Task GetSharedTimetablesAsync_UserIsRoomMember_ReturnsMainTimetable()
    {
        var ownerId = await _context.SeedProfileAsync();
        var memberId = await _context.SeedProfileAsync();
        var mainTimetable = await _context.SeedTimetableAsync(ownerId);

        _context.RoomMembers.Add(
            new RoomMember
            {
                RoomId = mainTimetable.RoomId,
                UserId = memberId,
                Role = RoomRole.Viewer,
            }
        );
        await _context.SaveChangesAsync();

        var result = await _service.GetSharedTimetablesAsync(memberId);

        var sharedTimetable = result.ShouldHaveSingleItem();
        sharedTimetable.Id.ShouldBe(mainTimetable.Id);
        sharedTimetable.Name.ShouldBe(mainTimetable.Name);
    }

    [Fact]
    public async Task GetSharedTimetablesAsync_SharedRoomHasAdditionalTimetable_ListsItUnderTheMainOne()
    {
        var ownerId = await _context.SeedProfileAsync();
        var memberId = await _context.SeedProfileAsync();
        var mainTimetable = await _context.SeedTimetableAsync(ownerId);
        var additionalTimetable = CreateTimetable(
            roomId: mainTimetable.RoomId,
            userId: memberId,
            name: "Member timetable"
        );

        _context.Timetables.Add(additionalTimetable);
        _context.RoomMembers.Add(
            new RoomMember
            {
                RoomId = mainTimetable.RoomId,
                UserId = memberId,
                Role = RoomRole.Editor,
            }
        );
        await _context.SaveChangesAsync();

        var result = await _service.GetSharedTimetablesAsync(memberId);

        var sharedTimetable = result.ShouldHaveSingleItem();
        sharedTimetable.Id.ShouldBe(mainTimetable.Id);
        sharedTimetable.Id.ShouldNotBe(additionalTimetable.Id);
        sharedTimetable.Profile.UserId.ShouldBe(ownerId);
        sharedTimetable
            .Timetables.Select(t => (t.Id, t.Profile.UserId))
            .ShouldBe([(mainTimetable.Id, ownerId), (additionalTimetable.Id, memberId)]);
    }

    [Fact]
    public async Task GetSharedTimetablesAsync_UserIsNotRoomMember_DoesNotReturnTimetable()
    {
        var ownerId = await _context.SeedProfileAsync();
        var userId = await _context.SeedProfileAsync();
        await _context.SeedTimetableAsync(ownerId);

        var result = await _service.GetSharedTimetablesAsync(userId);

        result.ShouldBeEmpty();
    }

    // === UpdateTimetableAsync ===

    [Fact]
    public async Task UpdateTimetableAsync_ExistingTimetable_UpdatesNameAndMetaData()
    {
        var userId = await _context.SeedProfileAsync();
        var timetable = await _context.SeedTimetableAsync(userId);
        var newMetaData = CreateMetaData(2, "CS2030", "TUT", "#00FF00");

        var request = new UpdateTimetableRequest { Name = "Updated", MetaData = newMetaData };
        await _service.UpdateTimetableAsync(timetable.Id, request, userId);

        _context.ChangeTracker.Clear();

        var saved = await _context.Timetables.FindAsync(timetable.Id);

        saved.ShouldNotBeNull();
        saved.Name.ShouldBe("Updated");
        saved.MetaData.ShouldBe(newMetaData);
    }

    [Fact]
    public async Task UpdateTimetableAsync_NameOnly_RenamesAndKeepsModules()
    {
        var userId = await _context.SeedProfileAsync();
        var metaData = CreateMetaData(2, "CS2030", "TUT", "bg-sky-400");
        var timetable = await _context.SeedTimetableAsync(userId, metaData);

        var roomId = await _service.UpdateTimetableAsync(
            timetable.Id,
            new UpdateTimetableRequest { Name = "Renamed" },
            userId
        );

        roomId.ShouldBeNull();
        _context.ChangeTracker.Clear();
        var saved = (await _context.Timetables.FindAsync(timetable.Id))!;
        saved.Name.ShouldBe("Renamed");
        saved.MetaData.ShouldBe(metaData);
    }

    [Fact]
    public async Task UpdateTimetableAsync_NonExistingTimetable_ThrowsNotFoundException()
    {
        var userId = await _context.SeedProfileAsync();
        var request = new UpdateTimetableRequest { Name = "X", MetaData = [] };

        await Should.ThrowAsync<NotFoundException>(() =>
            _service.UpdateTimetableAsync(Guid.NewGuid(), request, userId)
        );
    }

    [Fact]
    public async Task UpdateTimetableAsync_WrongUser_ThrowsNotFoundException()
    {
        var userId = await _context.SeedProfileAsync();
        var timetable = await _context.SeedTimetableAsync(userId);
        var request = new UpdateTimetableRequest { Name = "X", MetaData = [] };

        await Should.ThrowAsync<NotFoundException>(() =>
            _service.UpdateTimetableAsync(timetable.Id, request, Guid.NewGuid())
        );
    }

    // === UpsertTimetableAsync ===

    private static CreateTimetableRequest CreateRequest(List<TimetableModule>? metaData = null) =>
        new()
        {
            Name = "Test",
            Semester = 1,
            AcademicYear = "2024-2025",
            MetaData = metaData ?? CreateMetaData(),
        };

    private static Timetable CreateTimetable(
        Guid? roomId = null,
        Guid? userId = null,
        List<TimetableModule>? metaData = null,
        string name = "Test"
    )
    {
        var id = Guid.NewGuid();
        return new Timetable
        {
            Id = id,
            Name = name,
            RoomId = roomId ?? id,
            UserId = userId ?? Guid.NewGuid(),
            Semester = 1,
            AcademicYear = "2024-2025",
            CreatedAt = DateTime.UtcNow,
            MetaData = metaData ?? [],
        };
    }

    private static List<TimetableModule> CreateMetaData(
        int count = 1,
        string moduleCode = "CS1010",
        string lessonType = "LEC",
        string colour = "#FF0000"
    )
    {
        return
        [
            .. Enumerable
                .Range(1, count)
                .Select(i => new TimetableModule
                {
                    ModuleCode = moduleCode,
                    LessonNo = $"{i:D2}",
                    LessonType = lessonType,
                    Colour = colour,
                }),
        ];
    }
}
