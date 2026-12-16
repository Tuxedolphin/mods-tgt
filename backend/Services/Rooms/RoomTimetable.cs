using Backend.Models;

namespace Backend.Services.Rooms;

/// <summary>
/// A timetable held in memory while its room is open. Immutable: edits replace the instance, so
/// a commit always saves a consistent snapshot.
/// </summary>
public sealed record RoomTimetable
{
    public required Guid Id { get; init; }

    /// <summary>The owner, or <c>null</c> if their account was deleted.</summary>
    public required Guid? UserId { get; init; }

    public required string Name { get; init; }
    public required int Semester { get; init; }
    public required string AcademicYear { get; init; }
    public required IReadOnlyList<TimetableModule> MetaData { get; init; }
    public required Guid RoomId { get; init; }

    /// <summary>The timetable this one was copied from, if any.</summary>
    public Guid? OriginalTimetableId { get; init; }

    public DateTime CreatedAt { get; init; }
}
