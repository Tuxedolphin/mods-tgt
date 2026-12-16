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

    public async Task<List<TimetableSummaryResponse>> GetTimetablesAsync(Guid userId)
    {
        return await _context
            .Timetables.AsNoTracking()
            .Where(t => t.UserId == userId && t.Id == t.RoomId)
            .OrderBy(t => t.CreatedAt)
            .Select(t => new TimetableSummaryResponse
            {
                Id = t.Id,
                Name = t.Name,
                Semester = t.Semester,
                AcademicYear = t.AcademicYear,
                CreatedAt = t.CreatedAt,
            })
            .ToListAsync();
    }

    public async Task<Guid?> UpdateTimetableAsync(
        Guid id,
        UpdateTimetableRequest request,
        Guid userId
    )
    {
        var timetable = await FindOwnedAsync(id, userId);

        timetable.Name = request.Name;
        if (request.MetaData is { } metaData)
            timetable.MetaData = [.. metaData];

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

    public async Task<List<SharedTimetableSummaryResponse>> GetSharedTimetablesAsync(Guid userId)
    {
        var timetables = await _context
            .Timetables.AsNoTracking()
            .Where(t =>
                t.RoomId == t.Id
                && _context.RoomMembers.Any(r => r.UserId == userId && r.RoomId == t.RoomId)
            )
            .ToListAsync();

        var ownerIds = timetables
            .Where(t => t.UserId is not null)
            .Select(t => t.UserId!.Value)
            .Distinct()
            .ToList();

        var profilesById = await _context
            .Profiles.AsNoTracking()
            .Where(p => ownerIds.Contains(p.Id))
            .ToDictionaryAsync(p => p.Id);

        return timetables.ConvertAll(t => new SharedTimetableSummaryResponse
        {
            Id = t.Id,
            Name = t.Name,
            Semester = t.Semester,
            AcademicYear = t.AcademicYear,
            CreatedAt = t.CreatedAt,
            Profile =
                t.UserId is { } ownerId && profilesById.TryGetValue(ownerId, out var profile)
                    ? _profileResponseMapper.ToResponse(profile)
                    : ProfileResponse.DeletedUser,
        });
    }

    private async Task<Timetable> FindOwnedAsync(Guid timetableId, Guid userId) =>
        await _context.Timetables.FirstOrDefaultAsync(t => t.Id == timetableId && t.UserId == userId)
        ?? throw new NotFoundException("Timetable not found.");
}
