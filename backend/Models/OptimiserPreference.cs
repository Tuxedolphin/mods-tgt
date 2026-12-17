using System.ComponentModel.DataAnnotations;

namespace Backend.Models;

/// <summary>One kind of lesson of one module, such as CS2100's tutorial.</summary>
public record LessonKey
{
    [Required, MaxLength(TimetableLimits.FieldLength)]
    public required string ModuleCode { get; init; }

    [Required, MaxLength(TimetableLimits.FieldLength)]
    public required string LessonType { get; init; }
}

public record PreferencePayload : IValidatableObject
{
    /// <summary>Minutes from midnight.</summary>
    [Range(0, 1440)]
    public int? EarliestStart { get; init; }

    [Range(0, 1440)]
    public int? LatestEnd { get; init; }

    [MaxLength(7)]
    public IReadOnlyList<WeekDay> DaysOff { get; init; } = [];

    public bool LunchBreak { get; init; }
    public bool CompactDays { get; init; }
    public bool FewerCampusDays { get; init; }

    [Range(1, 12)]
    public int? MaxConsecutiveHours { get; init; }

    /// <summary>Lessons that must keep their current class.</summary>
    [MaxLength(TimetableLimits.MaxModules)]
    public IReadOnlyList<LessonKey> Pinned { get; init; } = [];

    /// <summary>Lessons watched online, which can overlap anything.</summary>
    [MaxLength(TimetableLimits.MaxModules)]
    public IReadOnlyList<LessonKey> Recorded { get; init; } = [];

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (EarliestStart >= LatestEnd)
            yield return new ValidationResult("The earliest start must be before the latest end.");
        if (DaysOff.Any(d => !Enum.IsDefined(d)))
            yield return new ValidationResult("Unknown day.");
    }
}

public class OptimiserPreference
{
    public required Guid UserId { get; set; }
    public required Guid RoomId { get; set; }
    public required PreferencePayload Payload { get; set; }
    public required DateTime UpdatedAt { get; set; }
}

/// <summary>The latest suggestion for everyone in a room, kept so each member can open it.</summary>
public class OptimiserResult
{
    public required Guid RoomId { get; set; }
    public required string PayloadJson { get; set; }
}
