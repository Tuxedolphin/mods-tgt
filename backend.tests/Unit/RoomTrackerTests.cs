using Backend.DTOs;
using Backend.Exceptions;
using Backend.Models;
using Backend.Services.Rooms;
using Shouldly;

namespace Backend.Tests.Unit;

public class RoomTrackerTests
{
    private readonly RoomTracker _tracker = new();

    // === AddRoom ===

    [Fact]
    public void AddRoom_NewRoom_ReturnsTrue()
    {
        var result = _tracker.AddRoom(Guid.NewGuid());
        result.ShouldBeTrue();
    }

    [Fact]
    public void AddRoom_DuplicateRoom_ReturnsFalse()
    {
        var roomId = Guid.NewGuid();

        _tracker.AddRoom(roomId);
        var result = _tracker.AddRoom(roomId);

        result.ShouldBeFalse();
    }

    // === RoomExists ===

    [Fact]
    public void RoomExists_GetExistingRoom_ReturnsTrue()
    {
        var roomId = Guid.NewGuid();

        _tracker.AddRoom(roomId);
        var result = _tracker.RoomExists(roomId);

        result.ShouldBeTrue();
    }

    [Fact]
    public void RoomExists_GetNonExistingRoom_ReturnsFalse()
    {
        _tracker.AddRoom(Guid.NewGuid());
        var result = _tracker.RoomExists(Guid.NewGuid());

        result.ShouldBeFalse();
    }

    [Fact]
    public void RoomExists_GetRoomFromEmptyTracker_ReturnsFalse()
    {
        var result = _tracker.RoomExists(Guid.NewGuid());
        result.ShouldBeFalse();
    }

    // === Connection room membership ===

    [Fact]
    public void Visibility_DefinesCurrentVisibilityModes()
    {
        Enum.GetValues<Visibility>()
            .ShouldBe([Visibility.PublicView, Visibility.PublicEdit, Visibility.Restricted]);
    }

    [Fact]
    public void MoveConnectionToRoom_PublicRoom_AllowsNonMember()
    {
        var roomId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        const string connectionId = "connection";

        _tracker.SetRoom(roomId, new RoomInit([], [], [], Visibility.PublicView));
        _tracker.RegisterConnection(connectionId, userId);

        Should.NotThrow(() => _tracker.MoveConnectionToRoom(connectionId, userId, roomId));
    }

    [Fact]
    public void MoveConnectionToRoom_RestrictedRoom_RejectsNonMember()
    {
        var roomId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        const string connectionId = "connection";

        _tracker.SetRoom(roomId, new RoomInit([], [], [], Visibility.Restricted));
        _tracker.RegisterConnection(connectionId, userId);

        Should.Throw<ForbiddenException>(() =>
            _tracker.MoveConnectionToRoom(connectionId, userId, roomId)
        );
    }

    [Fact]
    public void MoveConnectionToRoom_ExistingRoom_AssociatesConnectionWithRoom()
    {
        var roomId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        const string connectionId = "connection";

        _tracker.AddRoom(roomId);
        _tracker.SetMemberRole(roomId, userId, RoomRole.Viewer);
        _tracker.RegisterConnection(connectionId, userId);
        _tracker.MoveConnectionToRoom(connectionId, userId, roomId);

        _tracker.TryGetRoomOfConnection(connectionId, out var currentRoomId).ShouldBeTrue();
        currentRoomId.ShouldBe(roomId);
    }

    [Fact]
    public void MoveConnectionToRoom_NonExistingRoom_ReturnsNull()
    {
        var userId = Guid.NewGuid();
        const string connectionId = "connection";
        _tracker.RegisterConnection(connectionId, userId);

        _tracker.MoveConnectionToRoom(connectionId, userId, Guid.NewGuid()).ShouldBeNull();
    }

    [Fact]
    public void MoveConnectionToRoom_RegisteredConnection_AssociatesConnectionWithRoom()
    {
        var roomId = Guid.NewGuid();
        var userId = Guid.NewGuid();

        _tracker.AddRoom(roomId);
        const string connectionId = "connection";
        AddConnectionToRoom(roomId, userId, connectionId);

        _tracker.TryGetRoomOfConnection(connectionId, out var resultRoomId).ShouldBeTrue();
        resultRoomId.ShouldBe(roomId);
    }

    [Fact]
    public void MoveConnectionToRoom_ConnectionRejoinsSameRoom_ReturnsSameRoom()
    {
        var roomId = Guid.NewGuid();
        var userId = Guid.NewGuid();

        const string connectionId = "connection";
        AddConnectionToRoom(roomId, userId, connectionId);
        var result = _tracker.MoveConnectionToRoom(connectionId, userId, roomId);

        result.ShouldNotBeNull().PreviousRoomId.ShouldBe(roomId);
    }

    [Fact]
    public void MoveConnectionToRoom_ConnectionInDifferentRoom_ReturnsPreviousRoomAndMovesConnection()
    {
        var userId = Guid.NewGuid();
        var initialRoomId = Guid.NewGuid();
        var newRoomId = Guid.NewGuid();

        const string connectionId = "connection";
        AddConnectionToRoom(initialRoomId, userId, connectionId);
        _tracker.AddRoom(newRoomId);
        _tracker.SetMemberRole(newRoomId, userId, RoomRole.Viewer);
        var move = _tracker.MoveConnectionToRoom(connectionId, userId, newRoomId);

        move.ShouldNotBeNull().PreviousRoomId.ShouldBe(initialRoomId);
        _tracker.TryGetRoomOfConnection(connectionId, out var currentRoomId).ShouldBeTrue();
        currentRoomId.ShouldBe(newRoomId);
    }

    [Fact]
    public void MoveConnectionToRoom_UserHasAnotherConnection_PreservesPreviousRoomPresence()
    {
        var userId = Guid.NewGuid();
        var initialRoomId = Guid.NewGuid();
        var newRoomId = Guid.NewGuid();

        const string connectionId = "connection";
        AddConnectionToRoom(initialRoomId, userId, connectionId);
        AddConnectionToRoom(initialRoomId, userId, "other-connection");
        _tracker.AddRoom(newRoomId);
        _tracker.SetMemberRole(newRoomId, userId, RoomRole.Viewer);
        _tracker.MoveConnectionToRoom(connectionId, userId, newRoomId);

        _tracker.TryGetUsersInRoom(initialRoomId, out var users);
        _tracker.TryGetRoomOfConnection(connectionId, out var resultRoomId).ShouldBeTrue();

        users.ShouldBe([userId]);
        resultRoomId.ShouldBe(newRoomId);
    }

    // === GetRoomOfConnection ===

    [Fact]
    public void TryGetRoomOfConnection_GetFromEmptyTracker_ReturnsFalse()
    {
        var result = _tracker.TryGetRoomOfConnection("missing", out _);
        result.ShouldBeFalse();
    }

    [Fact]
    public void TryGetRoomOfConnection_GetNonExistingConnection_ReturnsFalse()
    {
        _tracker.AddRoom(Guid.NewGuid());
        var result = _tracker.TryGetRoomOfConnection("missing", out _);
        result.ShouldBeFalse();
    }

    [Fact]
    public void TryGetRoomOfConnection_GetDifferentConnectionFromAdded_ReturnsFalse()
    {
        var roomId = Guid.NewGuid();

        AddConnectionToRoom(roomId, Guid.NewGuid(), "existing");

        var result = _tracker.TryGetRoomOfConnection("missing", out _);
        result.ShouldBeFalse();
    }

    [Fact]
    public void TryGetRoomOfConnection_GetExistingConnection_ReturnsTrueAndCorrectRoomId()
    {
        var roomId = Guid.NewGuid();
        var userId = Guid.NewGuid();

        const string connectionId = "connection";
        AddConnectionToRoom(roomId, userId, connectionId);
        var result = _tracker.TryGetRoomOfConnection(connectionId, out var resultRoomId);

        result.ShouldBeTrue();
        resultRoomId.ShouldBe(roomId);
    }

    [Fact]
    public void TryGetRoomOfConnection_AfterRepeatedJoin_ReturnsCorrectRoomId()
    {
        var roomId = Guid.NewGuid();
        var userId = Guid.NewGuid();

        const string connectionId = "connection";
        AddConnectionToRoom(roomId, userId, connectionId);
        _tracker.MoveConnectionToRoom(connectionId, userId, roomId);
        var result = _tracker.TryGetRoomOfConnection(connectionId, out var resultRoomId);

        result.ShouldBeTrue();
        resultRoomId.ShouldBe(roomId);
    }

    // === GetTimetablesInRoom ===

    [Fact]
    public void TryGetTimetablesInRoom_GetNonExistingRoom_ReturnsFalse()
    {
        var result = _tracker.TryGetTimetablesInRoom(Guid.NewGuid(), out _);

        result.ShouldBeFalse();
    }

    [Fact]
    public void TryGetTimetablesInRoom_GetFromEmptyRoom_ReturnsTrue()
    {
        var roomId = Guid.NewGuid();
        _tracker.AddRoom(roomId);

        var result = _tracker.TryGetTimetablesInRoom(roomId, out var timetables);

        result.ShouldBeTrue();
        timetables.ShouldBe([]);
    }

    [Fact]
    public void TryGetTimetablesInRoom_GetFromExistingRoom_ReturnsCorrectList()
    {
        var roomId = Guid.NewGuid();
        var timetable = MakeTimetable(roomId);

        _tracker.AddRoom(roomId);
        _tracker.AddOrUpdateTimetable(timetable);

        var result = _tracker.TryGetTimetablesInRoom(roomId, out var timetables);

        result.ShouldBeTrue();
        timetables.ShouldBe([timetable]);
    }

    // === GetUsersInRoom ===

    [Fact]
    public void TryGetUsersInRoom_GetNonExistingRoom_ReturnsFalse()
    {
        var result = _tracker.TryGetUsersInRoom(Guid.NewGuid(), out _);

        result.ShouldBeFalse();
    }

    [Fact]
    public void TryGetUsersInRoom_GetFromEmptyRoom_ReturnsTrue()
    {
        var roomId = Guid.NewGuid();
        _tracker.AddRoom(roomId);

        var result = _tracker.TryGetUsersInRoom(roomId, out var users);

        result.ShouldBeTrue();
        users.ShouldBe([]);
    }

    [Fact]
    public void TryGetUsersInRoom_GetFromExistingRoom_ReturnsCorrectList()
    {
        var roomId = Guid.NewGuid();
        var userId = Guid.NewGuid();

        AddConnectionToRoom(roomId, userId, "connection");
        AddConnectionToRoom(roomId, userId, "other-connection");

        var result = _tracker.TryGetUsersInRoom(roomId, out var users);

        result.ShouldBeTrue();
        users.ShouldBe([userId]);
    }

    // === LeaveConnectionFromRoom ===

    [Fact]
    public void LeaveConnectionFromRoom_EmptyRoom_ReturnsNull()
    {
        var roomId = Guid.NewGuid();
        _tracker.AddRoom(roomId);

        var result = _tracker.LeaveConnectionFromRoom("missing", roomId);

        result.ShouldBeNull();
    }

    [Fact]
    public void LeaveConnectionFromRoom_NonExistingConnection_ReturnsNull()
    {
        var result = _tracker.LeaveConnectionFromRoom("missing", Guid.NewGuid());

        result.ShouldBeNull();
    }

    [Fact]
    public void LeaveConnectionFromRoom_UserHasAnotherConnection_PreservesUserPresence()
    {
        var roomId = Guid.NewGuid();
        var userId = Guid.NewGuid();

        const string connectionId = "connection";
        AddConnectionToRoom(roomId, userId, connectionId);
        AddConnectionToRoom(roomId, userId, "other-connection");

        var departure = _tracker.LeaveConnectionFromRoom(connectionId, roomId);
        _tracker.TryGetUsersInRoom(roomId, out var users);

        users.ShouldBe([userId]);
        departure.ShouldNotBeNull();
        departure.UserId.ShouldBe(userId);
    }

    [Fact]
    public void LeaveConnectionFromRoom_ExistingRoom_RoomRemainsOpen()
    {
        var roomId = Guid.NewGuid();
        var userId = Guid.NewGuid();

        const string connectionId = "connection";
        AddConnectionToRoom(roomId, userId, connectionId);

        var departure = _tracker.LeaveConnectionFromRoom(connectionId, roomId);

        departure.ShouldNotBeNull();
        _tracker.RoomExists(roomId).ShouldBeTrue();
    }

    [Fact]
    public void SetRoom_WithEditorsAndViewers_PopulatesBothAtomically()
    {
        var roomId = Guid.NewGuid();
        IReadOnlyCollection<Guid> editors = [Guid.NewGuid(), Guid.NewGuid()];
        IReadOnlyCollection<Guid> viewers = [Guid.NewGuid()];

        _tracker.SetRoom(roomId, new RoomInit(editors, viewers, []));

        _tracker.TryGetEditorsInRoom(roomId, out var editorsRes).ShouldBeTrue();
        _tracker.TryGetViewersInRoom(roomId, out var viewersRes).ShouldBeTrue();

        editorsRes.ShouldBe(editors, ignoreOrder: true);
        viewersRes.ShouldBe(viewers, ignoreOrder: true);
    }

    // === Member roles ===

    [Fact]
    public void SetMemberRole_NonExistingRoom_ReturnsFalse()
    {
        var result = _tracker.SetMemberRole(
            Guid.NewGuid(),
            Guid.NewGuid(),
            RoomRole.Editor
        );
        result.ShouldBeFalse();
    }

    [Fact]
    public void SetMemberRole_EditorToViewer_MovesRoleAtomically()
    {
        var roomId = Guid.NewGuid();
        var userId = Guid.NewGuid();

        _tracker.AddRoom(roomId);
        _tracker.SetMemberRole(roomId, userId, RoomRole.Editor);
        var result = _tracker.SetMemberRole(roomId, userId, RoomRole.Viewer);

        result.ShouldBeTrue();
        _tracker.TryGetEditorsInRoom(roomId, out var editors).ShouldBeTrue();
        _tracker.TryGetViewersInRoom(roomId, out var viewers).ShouldBeTrue();
        editors.ShouldNotContain(userId);
        viewers.ShouldContain(userId);
    }

    [Fact]
    public void RemoveMemberRoleAndConnections_ConnectedMember_RemovesRoleAndRoomConnections()
    {
        var roomId = Guid.NewGuid();
        var userId = Guid.NewGuid();

        AddConnectionToRoom(roomId, userId, "connection-1");
        AddConnectionToRoom(roomId, userId, "connection-2");
        _tracker.SetMemberRole(roomId, userId, RoomRole.Editor);

        var result = _tracker.RemoveMemberRoleAndConnections(roomId, userId);

        result.ShouldBe(["connection-1", "connection-2"], ignoreOrder: true);
        _tracker.TryGetEditorsInRoom(roomId, out var editors).ShouldBeTrue();
        _tracker.TryGetViewersInRoom(roomId, out var viewers).ShouldBeTrue();
        _tracker.TryGetUsersInRoom(roomId, out var users).ShouldBeTrue();
        editors.ShouldBeEmpty();
        viewers.ShouldBeEmpty();
        users.ShouldBeEmpty();
    }

    // === CloseRoom clears roles ===

    [Fact]
    public void CloseRoom_ClearsEditorsAndViewers()
    {
        var roomId = Guid.NewGuid();

        _tracker.AddRoom(roomId);
        _tracker.SetMemberRole(roomId, Guid.NewGuid(), RoomRole.Editor);
        _tracker.SetMemberRole(roomId, Guid.NewGuid(), RoomRole.Viewer);

        _tracker.CloseRoom(roomId);

        _tracker.TryGetEditorsInRoom(roomId, out _).ShouldBeFalse();
        _tracker.TryGetViewersInRoom(roomId, out _).ShouldBeFalse();
    }

    // === AddOrUpdateTimetable

    [Fact]
    public void AddOrUpdateTimetable_AddTimetableToNonExistingRoom_ReturnsFalse()
    {
        var result = _tracker.AddOrUpdateTimetable(MakeTimetable());
        result.ShouldBeFalse();
    }

    [Fact]
    public void AddOrUpdateTimetable_AddTimetableToExistingRoom_ReturnsTrue()
    {
        var roomId = Guid.NewGuid();

        _tracker.AddRoom(roomId);
        var result = _tracker.AddOrUpdateTimetable(MakeTimetable(roomId));

        result.ShouldBeTrue();
    }

    [Fact]
    public void AddOrUpdateTimetable_AddTimetableToExistingRoom_AddsTimetableToList()
    {
        var roomId = Guid.NewGuid();
        var timetable = MakeTimetable(roomId);

        _tracker.AddRoom(roomId);
        _tracker.AddOrUpdateTimetable(timetable);

        var result = _tracker.GetTimetableById(roomId, timetable.Id);
        result.ShouldBe(timetable);
    }

    [Fact]
    public void AddOrUpdateTimetable_UpdateTimetableInExistingRoom_UpdatesRelevantTimetable()
    {
        var roomId = Guid.NewGuid();
        var timetable = MakeTimetable(roomId);

        const string changedName = "Name has been changed!";

        _tracker.AddRoom(roomId);
        _tracker.AddOrUpdateTimetable(timetable);

        var updated = new RoomTimetable
        {
            Id = timetable.Id,
            Name = changedName,
            RoomId = timetable.RoomId,
            UserId = timetable.UserId,
            Semester = timetable.Semester,
            AcademicYear = timetable.AcademicYear,
            CreatedAt = timetable.CreatedAt,
            MetaData = [],
        };
        _tracker.AddOrUpdateTimetable(updated);

        var result = _tracker.GetTimetableById(roomId, timetable.Id);

        result.ShouldNotBeNull();
        result.Name.ShouldBe(changedName);
    }

    [Fact]
    public void AddOrUpdateTimetable_UpdateTimetableInExistingRoom_AddsTimetableToChangesTimetablesList()
    {
        var roomId = Guid.NewGuid();
        var timetable = MakeTimetable(roomId);

        _tracker.AddRoom(roomId);
        _tracker.AddOrUpdateTimetable(timetable);

        _tracker.TakePendingChanges(roomId)!.Changed.ShouldBe([timetable]);
    }

    // === GetTimetableById ===

    [Fact]
    public void GetTimetableById_GetFromNonExistingRoom_ReturnsNull()
    {
        var result = _tracker.GetTimetableById(Guid.NewGuid(), Guid.NewGuid());
        result.ShouldBeNull();
    }

    [Fact]
    public void GetTimetableById_GetExistingTimetable_ReturnsTimetable()
    {
        var roomId = Guid.NewGuid();
        var timetable = MakeTimetable(roomId);

        _tracker.AddRoom(roomId);
        _tracker.AddOrUpdateTimetable(timetable);

        var result = _tracker.GetTimetableById(roomId, timetable.Id);
        result.ShouldBe(timetable);
    }

    [Fact]
    public void GetTimetableById_GetExistingTimetableFromDifferentRoom_ReturnsNull()
    {
        var roomId = Guid.NewGuid();
        var otherRoomId = Guid.NewGuid();

        var timetable = MakeTimetable(roomId);

        _tracker.AddRoom(roomId);
        _tracker.AddRoom(otherRoomId);
        _tracker.AddOrUpdateTimetable(timetable);

        var result = _tracker.GetTimetableById(otherRoomId, timetable.Id);

        result.ShouldBeNull();
    }

    // === DeleteTimetable ===

    [Fact]
    public void DeleteTimetable_DeleteOnNonExistingRoom_ReturnsFalse()
    {
        var result = _tracker.DeleteTimetable(Guid.NewGuid(), Guid.NewGuid());
        result.ShouldBeFalse();
    }

    [Fact]
    public void DeleteTimetable_TimetableNotInRoom_ReturnsFalse()
    {
        var roomId = Guid.NewGuid();

        _tracker.AddRoom(roomId);
        var result = _tracker.DeleteTimetable(roomId, Guid.NewGuid());

        result.ShouldBeFalse();
    }

    [Fact]
    public void DeleteTimetable_DeleteExistingTimetable_RemovesTimetableFromCache()
    {
        var roomId = Guid.NewGuid();
        var timetable = MakeTimetable(roomId);

        _tracker.AddRoom(roomId);
        _tracker.AddOrUpdateTimetable(timetable);

        var success = _tracker.DeleteTimetable(roomId, timetable.Id);
        var exists = _tracker.GetTimetableById(roomId, timetable.Id);

        success.ShouldBeTrue();
        exists.ShouldBeNull();
    }

    [Fact]
    public void DeleteTimetable_DeleteExistingTimetable_AddsTimetableToDeletedList()
    {
        var roomId = Guid.NewGuid();
        var timetable = MakeTimetable(roomId);

        _tracker.AddRoom(roomId);
        _tracker.AddOrUpdateTimetable(timetable);

        var success = _tracker.DeleteTimetable(roomId, timetable.Id);
        success.ShouldBeTrue();

        _tracker.TakePendingChanges(roomId)!.Deleted.ShouldBe([timetable.Id]);
    }

    [Fact]
    public void DeleteTimetable_TimetablePreviouslyChanged_RemovesFromChangedAndAddsToDeleted()
    {
        var roomId = Guid.NewGuid();
        var timetable = MakeTimetable(roomId);

        _tracker.AddRoom(roomId);
        _tracker.AddOrUpdateTimetable(timetable);

        _tracker.DeleteTimetable(roomId, timetable.Id);

        var pending = _tracker.TakePendingChanges(roomId)!;
        pending.Deleted.ShouldBe([timetable.Id]);
        pending.Changed.ShouldBeEmpty();
    }

    // === SetRoom ===

    [Fact]
    public void SetRoom_SetRoomWithEmpty_SetsCorrectly()
    {
        var roomId = Guid.NewGuid();

        _tracker.SetRoom(roomId, new RoomInit([], [], []));

        _tracker.TryGetTimetablesInRoom(roomId, out var timetables).ShouldBeTrue();
        _tracker.TryGetUsersInRoom(roomId, out var users).ShouldBeTrue();

        timetables.ShouldBeEmpty();
        users.ShouldBeEmpty();
    }

    [Fact]
    public void SetRoom_SetRoomWithFilledLists_SetsCorrectly()
    {
        var roomId = Guid.NewGuid();

        IReadOnlyCollection<Guid> users = [Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid()];
        IReadOnlyCollection<RoomTimetable> timetables =
        [
            MakeTimetable(roomId),
            MakeTimetable(roomId),
        ];

        _tracker.SetRoom(roomId, new RoomInit([], users, timetables));
        foreach (var userId in users)
            AddConnectionToRoom(roomId, userId, userId.ToString());

        _tracker.TryGetTimetablesInRoom(roomId, out var timetablesRes).ShouldBeTrue();
        _tracker.TryGetUsersInRoom(roomId, out var usersRes).ShouldBeTrue();

        timetablesRes.ShouldBe(timetables, ignoreOrder: true);
        usersRes.ShouldBe(users, ignoreOrder: true);
    }

    [Fact]
    public void SetRoom_SetRoomOnExistingRoom_ReturnsFalse()
    {
        var roomId = Guid.NewGuid();

        _tracker.SetRoom(roomId, new RoomInit([], [], []));
        var res = _tracker.SetRoom(roomId, new RoomInit([], [], []));

        res.ShouldBeFalse();
    }

    [Fact]
    public void SetRoom_SetRoomWithWrongTimetableRoomId_ThrowsArgumentException()
    {
        var roomId = Guid.NewGuid();

        IReadOnlyCollection<Guid> users = [Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid()];
        IReadOnlyCollection<RoomTimetable> timetables =
        [
            MakeTimetable(roomId),
            MakeTimetable(Guid.NewGuid()),
        ];

        Action act = () => _tracker.SetRoom(roomId, new RoomInit([], [], timetables));

        act.ShouldThrow<ArgumentException>();
    }

    // === CloseRoom ===

    [Fact]
    public void CloseRoom_CloseNonExistentRoom_ReturnsFalse()
    {
        var result = _tracker.CloseRoom(Guid.NewGuid());

        result.ShouldBeFalse();
    }

    [Fact]
    public void CloseRoom_CloseExistingRoom_ReturnsTrue()
    {
        var roomId = Guid.NewGuid();

        _tracker.AddRoom(roomId);
        var result = _tracker.CloseRoom(roomId);

        result.ShouldBeTrue();
    }

    [Fact]
    public void CloseRoom_CloseExistingRoom_RemovesTimetablesFromCache()
    {
        var roomId = Guid.NewGuid();

        IReadOnlyCollection<RoomTimetable> timetables =
        [
            MakeTimetable(roomId),
            MakeTimetable(roomId),
        ];

        _tracker.SetRoom(roomId, new RoomInit([], [], timetables));
        _tracker.CloseRoom(roomId);

        _tracker.TryGetTimetablesInRoom(roomId, out _).ShouldBeFalse();
        _tracker.TryGetUsersInRoom(roomId, out _).ShouldBeFalse();

    }

    [Fact]
    public void CloseRoom_WithUnsavedChanges_IsRefused()
    {
        var roomId = Guid.NewGuid();
        var timetable = MakeTimetable(roomId);
        _tracker.SetRoom(roomId, new RoomInit([], [], [timetable]));
        _tracker.AddOrUpdateTimetable(timetable with { Name = "Changed!" });

        _tracker.CloseRoom(roomId).ShouldBeFalse();

        _tracker.TakePendingChanges(roomId);
        _tracker.CloseRoom(roomId).ShouldBeTrue();
    }

    [Fact]
    public void DiscardRoom_WithUnsavedChanges_RemovesRoom()
    {
        var roomId = Guid.NewGuid();
        var timetable = MakeTimetable(roomId);
        _tracker.SetRoom(roomId, new RoomInit([], [], [timetable]));
        _tracker.AddOrUpdateTimetable(timetable with { Name = "Changed!" });

        _tracker.DiscardRoom(roomId).ShouldBeTrue();

        _tracker.RoomExists(roomId).ShouldBeFalse();
    }

    // === DeleteTimetable across rooms ===

    [Fact]
    public void DeleteTimetable_TimetableOfAnotherRoom_IsRefused()
    {
        var myRoom = Guid.NewGuid();
        var otherRoom = Guid.NewGuid();
        var victim = MakeTimetable(otherRoom);
        _tracker.AddRoom(myRoom);
        _tracker.SetRoom(otherRoom, new RoomInit([], [], [victim]));

        _tracker.DeleteTimetable(myRoom, victim.Id).ShouldBeFalse();

        _tracker.TakePendingChanges(myRoom)!.IsEmpty.ShouldBeTrue();
        _tracker.GetTimetableById(otherRoom, victim.Id).ShouldNotBeNull();
    }

    [Fact]
    public void AddOrUpdateTimetable_AfterDelete_DoesNotBringItBack()
    {
        var roomId = Guid.NewGuid();
        var timetable = MakeTimetable(roomId);
        _tracker.SetRoom(roomId, new RoomInit([], [], [timetable]));
        _tracker.DeleteTimetable(roomId, timetable.Id);

        _tracker.AddOrUpdateTimetable(timetable with { Name = "Stale edit" }).ShouldBeFalse();

        _tracker.GetTimetableById(roomId, timetable.Id).ShouldBeNull();
        _tracker.TakePendingChanges(roomId)!.Changed.ShouldBeEmpty();
    }

    // === Pending changes ===

    [Fact]
    public void TakePendingChanges_UnknownRoom_ReturnsNull()
    {
        _tracker.TakePendingChanges(Guid.NewGuid()).ShouldBeNull();
    }

    [Fact]
    public void TakePendingChanges_ReturnsLatestVersionsAndLeavesNothingPending()
    {
        var roomId = Guid.NewGuid();
        var kept = MakeTimetable(roomId);
        var deleted = MakeTimetable(roomId);
        _tracker.SetRoom(roomId, new RoomInit([], [], [kept, deleted]));
        _tracker.AddOrUpdateTimetable(kept with { Name = "First" });
        _tracker.AddOrUpdateTimetable(kept with { Name = "Second" });
        _tracker.DeleteTimetable(roomId, deleted.Id);

        var pending = _tracker.TakePendingChanges(roomId)!;

        pending.Changed.Single().Name.ShouldBe("Second");
        pending.Deleted.ShouldBe([deleted.Id]);
        _tracker.TakePendingChanges(roomId)!.IsEmpty.ShouldBeTrue();
    }

    [Fact]
    public void TakePendingChanges_EditAfterTaking_IsPendingAgain()
    {
        var roomId = Guid.NewGuid();
        var timetable = MakeTimetable(roomId);
        _tracker.SetRoom(roomId, new RoomInit([], [], [timetable]));
        _tracker.AddOrUpdateTimetable(timetable with { Name = "Being saved" });
        _tracker.TakePendingChanges(roomId);

        _tracker.AddOrUpdateTimetable(timetable with { Name = "Edited during save" });

        _tracker.TakePendingChanges(roomId)!.Changed.Single().Name.ShouldBe("Edited during save");
    }

    [Fact]
    public void RestorePendingChanges_PutsBackWhatIsStillInTheRoom()
    {
        var roomId = Guid.NewGuid();
        var kept = MakeTimetable(roomId);
        var deletedSince = MakeTimetable(roomId);
        var deletedBefore = MakeTimetable(roomId);
        _tracker.SetRoom(roomId, new RoomInit([], [], [kept, deletedSince, deletedBefore]));
        _tracker.AddOrUpdateTimetable(kept with { Name = "Kept" });
        _tracker.AddOrUpdateTimetable(deletedSince with { Name = "Deleted since" });
        _tracker.DeleteTimetable(roomId, deletedBefore.Id);
        var taken = _tracker.TakePendingChanges(roomId)!;
        _tracker.DeleteTimetable(roomId, deletedSince.Id);

        _tracker.RestorePendingChanges(roomId, taken);

        var pending = _tracker.TakePendingChanges(roomId)!;
        pending.Changed.Select(t => t.Id).ShouldBe([kept.Id]);
        pending.Deleted.ShouldBe([deletedBefore.Id, deletedSince.Id], ignoreOrder: true);
    }

    [Fact]
    public async Task AcquireCommitLockAsync_SecondCaller_WaitsForFirst()
    {
        var roomId = Guid.NewGuid();
        _tracker.AddRoom(roomId);

        var first = await _tracker.AcquireCommitLockAsync(roomId);
        var second = _tracker.AcquireCommitLockAsync(roomId);
        second.IsCompleted.ShouldBeFalse();

        first!.Dispose();
        (await second).ShouldNotBeNull();
    }

    // === UpdateTimetable ===

    [Fact]
    public void UpdateTimetable_DeletedAndCommittedSinceRead_DoesNotBringItBack()
    {
        var roomId = Guid.NewGuid();
        var timetable = MakeTimetable(roomId);
        _tracker.SetRoom(roomId, new RoomInit([], [], [timetable]));
        var staleRead = _tracker.GetTimetableById(roomId, timetable.Id)!;
        _tracker.DeleteTimetable(roomId, timetable.Id);
        _tracker.TakePendingChanges(roomId);

        _tracker.UpdateTimetable(staleRead with { Name = "Late edit" }).ShouldBeFalse();

        _tracker.GetTimetableById(roomId, timetable.Id).ShouldBeNull();
        _tracker.TakePendingChanges(roomId)!.IsEmpty.ShouldBeTrue();
    }

    // === ForgetUser ===

    [Fact]
    public void ForgetUser_DiscardsOwnedRoomsAndOrphansTheirCopiesElsewhere()
    {
        var userId = Guid.NewGuid();
        var ownedRoom = Guid.NewGuid();
        var otherRoom = Guid.NewGuid();
        var theirCopy = MakeTimetable(otherRoom) with { UserId = userId };
        var someoneElses = MakeTimetable(otherRoom);
        _tracker.SetRoom(ownedRoom, new RoomInit([], [], [MakeTimetable(ownedRoom, id: ownedRoom) with { UserId = userId }]));
        _tracker.SetRoom(otherRoom, new RoomInit([userId], [], [theirCopy, someoneElses]));
        _tracker.AddOrUpdateTimetable(theirCopy with { Name = "Unsaved" });

        _tracker.ForgetUser(userId);

        _tracker.RoomExists(ownedRoom).ShouldBeFalse();
        var orphan = _tracker.GetTimetableById(otherRoom, theirCopy.Id).ShouldNotBeNull();
        orphan.UserId.ShouldBeNull();
        orphan.Name.ShouldBe("Unsaved");
        _tracker.GetTimetableById(otherRoom, someoneElses.Id).ShouldBe(someoneElses);
        _tracker.TryGetEditorsInRoom(otherRoom, out var editors);
        editors.ShouldBeEmpty();
        _tracker.TakePendingChanges(otherRoom)!.Changed.Single().UserId.ShouldBeNull();
    }

    // === TryGetAccess ===

    [Theory]
    [InlineData(Visibility.Restricted, false, false)]
    [InlineData(Visibility.PublicView, true, false)]
    [InlineData(Visibility.PublicEdit, true, true)]
    public void TryGetAccess_NonMember_FollowsVisibility(
        Visibility visibility,
        bool canView,
        bool canEdit
    )
    {
        var roomId = Guid.NewGuid();
        _tracker.SetRoom(roomId, new RoomInit([], [], [MakeTimetable(roomId, id: roomId)], visibility));

        _tracker.TryGetAccess(roomId, Guid.NewGuid(), out var access).ShouldBeTrue();

        access.Role.ShouldBeNull();
        access.CanView.ShouldBe(canView);
        access.CanEdit.ShouldBe(canEdit);
        access.CanManageMembers.ShouldBeFalse();
    }

    [Fact]
    public void TryGetAccess_Roles_AreResolved()
    {
        var roomId = Guid.NewGuid();
        var owner = Guid.NewGuid();
        var editor = Guid.NewGuid();
        var viewer = Guid.NewGuid();
        var main = MakeTimetable(roomId, id: roomId) with { UserId = owner };
        _tracker.SetRoom(roomId, new RoomInit([editor], [viewer], [main]));

        _tracker.TryGetAccess(roomId, owner, out var ownerAccess);
        _tracker.TryGetAccess(roomId, editor, out var editorAccess);
        _tracker.TryGetAccess(roomId, viewer, out var viewerAccess);

        ownerAccess.Role.ShouldBe(RoomRole.Owner);
        editorAccess.CanEdit.ShouldBeTrue();
        editorAccess.CanManageMembers.ShouldBeTrue();
        viewerAccess.CanView.ShouldBeTrue();
        viewerAccess.CanEdit.ShouldBeFalse();
    }

    private static RoomTimetable MakeTimetable(
        Guid? roomId = null,
        string name = "Test",
        Guid? id = null
    ) =>
        new()
        {
            Id = id ?? Guid.NewGuid(),
            Name = name,
            RoomId = roomId ?? Guid.NewGuid(),
            UserId = Guid.NewGuid(),
            Semester = 1,
            AcademicYear = "2024-2025",
            CreatedAt = DateTime.UtcNow,
            MetaData = [],
        };

    private void AddConnectionToRoom(Guid roomId, Guid userId, string connectionId)
    {
        if (!_tracker.RoomExists(roomId))
            _tracker.AddRoom(roomId);

        _tracker.SetMemberRole(roomId, userId, RoomRole.Viewer);
        _tracker.RegisterConnection(connectionId, userId);
        _tracker.MoveConnectionToRoom(connectionId, userId, roomId);
    }
}
