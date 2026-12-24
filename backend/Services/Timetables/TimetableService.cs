using Backend.Data;
using Backend.DTOs;
using Backend.DTOs.Mappings;
using Backend.Exceptions;
using Backend.Models;
using Backend.Services.Rooms;
using Microsoft.EntityFrameworkCore;

namespace Backend.Services.Timetables;

public class TimetableService(
    AppDbContext context,
    IRoomTracker roomTracker,
    IProfileResponseMapper profileResponseMapper
) : ITimetableService
{
    private readonly AppDbContext _context = context;
    private readonly IRoomTracker _roomTracker = roomTracker;
    private readonly IProfileResponseMapper _profileResponseMapper = profileResponseMapper;

    public async Task<TimetableResponse> CreateTimetableAsync(
        CreateTimetableRequest request,
        Guid userId
    )
    {
        // A new timetable is the main timetable of a new room, and the room takes its id
        var newId = Guid.NewGuid();

        _context.Rooms.Add(new Room { Id = newId, Visibility = Visibility.Restricted });

        Timetable timetable = new()
        {
            Id = newId,
            Name = request.Name,
            Semester = request.Semester,
            AcademicYear = request.AcademicYear,
            MetaData = request.MetaData,
            UserId = userId,
            RoomId = newId,
        };

        _context.Timetables.Add(timetable);
        await _context.SaveChangesAsync();

        return timetable.ToResponse();
    }

    public async Task DeleteTimetableAsync(Guid timetableId, Guid userId)
    {
        var timetable = await FindOwnedAsync(timetableId, userId);

        if (timetable.RoomId == timetable.Id)
        {
            await _context.Rooms.Where(r => r.Id == timetable.RoomId).ExecuteDeleteAsync();
            _roomTracker.DiscardRoom(timetable.RoomId);
            return;
        }

        _roomTracker.DeleteTimetable(timetable.RoomId, timetable.Id);
        _context.Timetables.Remove(timetable);
        await _context.SaveChangesAsync();
    }

    public async Task<TimetableResponse> GetTimetableByIdAsync(Guid timetableId, Guid userId)
    {
        var timetable = await FindOwnedAsync(timetableId, userId);

        return _roomTracker.GetTimetableById(timetable.RoomId, timetable.Id) is { } open
            ? open.ToTimetable().ToResponse()
            : timetable.ToResponse();
    }

    public Task<List<TimetableOverviewResponse>> GetTimetablesAsync(Guid userId) =>
        GetOverviewsAsync(_context.Timetables.Where(t => t.UserId == userId && t.Id == t.RoomId));

    public async Task<Guid?> UpdateTimetableAsync(
        Guid id,
        UpdateTimetableRequest request,
        Guid userId
    )
    {
        var timetable = await FindOwnedAsync(id, userId);

        timetable.ApplyUpdate(request);

        await _context.SaveChangesAsync();

        // Saved now rather than on the room's next commit, which may be a long way off if
        // nobody is in it. The open copy is updated too so the room shows and keeps the change.
        if (_roomTracker.GetTimetableById(timetable.RoomId, timetable.Id) is not { } open)
            return null;

        _roomTracker.UpdateTimetable(open.ApplyUpdate(request));
        return timetable.RoomId;
    }

    public async Task SaveRoomChangesAsync(Guid roomId, PendingRoomChanges changes)
    {
        await using var transaction = await _context.Database.BeginTransactionAsync();

        var changedIds = changes.Changed.Select(t => t.Id).ToList();
        var existing = await _context
            .Timetables.Where(t => t.RoomId == roomId && changedIds.Contains(t.Id))
            .ToDictionaryAsync(t => t.Id);

        foreach (var timetable in changes.Changed)
        {
            if (existing.TryGetValue(timetable.Id, out var row))
                timetable.ApplyTo(row);
            else
                _context.Timetables.Add(timetable.ToTimetable());
        }

        await _context.SaveChangesAsync();

        // The room filter stops a delete from reaching another room's timetables,
        // and the main timetable is only ever deleted together with its room
        var deletedIds = changes.Deleted.ToList();
        await _context
            .Timetables.Where(t => t.RoomId == roomId && t.Id != roomId && deletedIds.Contains(t.Id))
            .ExecuteDeleteAsync();

        await transaction.CommitAsync();
    }

    public Task<List<TimetableOverviewResponse>> GetSharedTimetablesAsync(Guid userId) =>
        GetOverviewsAsync(
            _context.Timetables.Where(t =>
                t.RoomId == t.Id
                && _context.RoomMembers.Any(r => r.UserId == userId && r.RoomId == t.RoomId)
            )
        );

    private async Task<List<TimetableOverviewResponse>> GetOverviewsAsync(
        IQueryable<Timetable> mainTimetables
    )
    {
        var roomIds = await mainTimetables.Select(t => t.RoomId).ToListAsync();

        // Edits stay with an open room until someone leaves it. The rooms are read before the
        // database, so one that closes in between has already been saved there
        var openRooms = new Dictionary<Guid, IReadOnlyCollection<RoomTimetable>>();
        foreach (var roomId in roomIds)
            if (_roomTracker.TryGetTimetablesInRoom(roomId, out var open))
                openRooms[roomId] = open;

        var saved = await _context
            .Timetables.AsNoTracking()
            .Where(t => roomIds.Contains(t.RoomId))
            .ToListAsync();
        var byRoom = saved
            .Where(t => !openRooms.ContainsKey(t.RoomId))
            .Select(t => t.ToRoomTimetable())
            .Concat(openRooms.Values.SelectMany(open => open))
            .OrderBy(t => t.CreatedAt)
            .ToLookup(t => t.RoomId);

        var userIds = byRoom.SelectMany(room => room).Select(t => t.UserId).OfType<Guid>().Distinct().ToList();
        var profilesById = await _context
            .Profiles.AsNoTracking()
            .Where(p => userIds.Contains(p.Id))
            .ToDictionaryAsync(p => p.Id);
        ProfileResponse ProfileOf(RoomTimetable t) =>
            t.UserId is { } id && profilesById.TryGetValue(id, out var profile)
                ? _profileResponseMapper.ToResponse(profile)
                : ProfileResponse.DeletedUser;

        return
        [
            .. byRoom
                .SelectMany(room => room)
                .Where(t => t.Id == t.RoomId)
                .OrderBy(t => t.CreatedAt)
                .Select(main => new TimetableOverviewResponse
                {
                    Id = main.Id,
                    Name = main.Name,
                    Semester = main.Semester,
                    AcademicYear = main.AcademicYear,
                    CreatedAt = main.CreatedAt,
                    Profile = ProfileOf(main),
                    Timetables =
                    [
                        .. byRoom[main.RoomId]
                            .OrderByDescending(t => t.Id == main.Id)
                            .Select(t => t.ToDetailedResponse(ProfileOf(t))),
                    ],
                }),
        ];
    }

    private async Task<Timetable> FindOwnedAsync(Guid timetableId, Guid userId) =>
        await _context.Timetables.FirstOrDefaultAsync(t => t.Id == timetableId && t.UserId == userId)
        ?? throw new NotFoundException("Timetable not found.");
}
