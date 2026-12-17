using System.ComponentModel.DataAnnotations;

namespace Backend.Models;

/// <summary>
/// One chosen lesson of a module, stored as JSON in <see cref="Timetable.MetaData"/>. A module NUSMods lists no
/// classes for is kept as one entry with no lesson type or number.
/// </summary>
public record TimetableModule : IValidatableObject
{
    [Required, MaxLength(TimetableLimits.FieldLength)]
    public required string ModuleCode { get; set; } = string.Empty;

    [Required(AllowEmptyStrings = true), MaxLength(TimetableLimits.FieldLength)]
    public required string LessonNo { get; set; } = string.Empty;

    [Required(AllowEmptyStrings = true), MaxLength(TimetableLimits.FieldLength)]
    public required string LessonType { get; set; } = string.Empty;

    /// <summary>A Tailwind background class such as <c>bg-emerald-400</c>. Older rows may have none.</summary>
    [MaxLength(TimetableLimits.FieldLength)]
    public string? Colour { get; set; }

    /// <summary>Set when the owner teaches the module: they can have any number of its classes.</summary>
    public bool? IsTa { get; set; }

    /// <summary>
    /// The one weekly meeting of the class they teach, such as <c>Tuesday|1600|1800</c>, or null for all of them.
    /// </summary>
    [MaxLength(TimetableLimits.FieldLength)]
    public string? Slot { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (LessonType.Length == 0 != (LessonNo.Length == 0))
            yield return new ValidationResult("A class needs both a lesson type and a class number.");
    }
}

public static class TimetableLimits
{
    public const int NameLength = 100;
    public const int FieldLength = 64;
    public const int MaxModules = 300;
}

public class Timetable
{
    public required Guid Id { get; set; }

    // Null once the owner deletes their account; copies they made in other rooms are kept
    public Guid? UserId { get; set; }

    public required string Name { get; set; } = null!;

    // The following fields are placed here, instead of TimetableModule since all the modules will have the same semester and academic year
    public required int Semester { get; set; }
    public required string AcademicYear { get; set; } = null!;

    public required ICollection<TimetableModule> MetaData { get; set; } = null!;

    // We will always have a room attached to each timetable
    public required Guid RoomId { get; set; }
    public Room Room { get; set; } = null!;

    // FK to itself (the original if this is a copy, else null) and the room
    public Guid? OriginalTimetableId { get; set; }
    public Timetable? OriginalTimetable { get; set; }

    // Basic info
    public DateTime CreatedAt { get; set; }
}
