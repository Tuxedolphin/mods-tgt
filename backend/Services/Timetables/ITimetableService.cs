using Backend.DTOs;
using Backend.Services.Rooms;

namespace Backend.Services.Timetables;

/// <summary>
/// Timetable operations over REST, plus saving the edits made inside open rooms.
/// </summary>
/// <remarks>
/// Every timetable lives in a room. A user's own timetable is the room's main timetable and has
/// the same id as the room; copies made inside the room share its room id. While a room is open,
/// <see cref="IRoomTracker"/> holds its timetables, so writes here go through the tracker when the
/// room is open and straight to the database otherwise.
/// </remarks>
public interface ITimetableService
{
    /// <summary>Gets the user's own (main) timetables.</summary>
    Task<List<TimetableSummaryResponse>> GetTimetablesAsync(Guid userId);

    /// <summary>Gets main timetables of rooms the user has been added to.</summary>
    Task<List<SharedTimetableSummaryResponse>> GetSharedTimetablesAsync(Guid userId);

    /// <exception cref="Backend.Exceptions.NotFoundException">The user owns no such timetable.</exception>
    Task<TimetableResponse> GetTimetableByIdAsync(Guid timetableId, Guid userId);

    /// <summary>Creates a timetable and the room it is the main timetable of.</summary>
    Task<TimetableResponse> CreateTimetableAsync(CreateTimetableRequest request, Guid userId);

    /// <returns>The id of the open room that holds the timetable, or null if its room is not open.</returns>
    /// <exception cref="Backend.Exceptions.NotFoundException">The user owns no such timetable.</exception>
    Task<Guid?> UpdateTimetableAsync(Guid id, UpdateTimetableRequest request, Guid userId);

    /// <summary>
    /// Deletes a timetable. Deleting a main timetable deletes its whole room, including copies
    /// other people made in it.
    /// </summary>
    /// <exception cref="Backend.Exceptions.NotFoundException">The user owns no such timetable.</exception>
    Task DeleteTimetableAsync(Guid id, Guid userId);

    /// <summary>Saves a room's pending edits in one transaction.</summary>
    Task SaveRoomChangesAsync(Guid roomId, PendingRoomChanges changes);
}
