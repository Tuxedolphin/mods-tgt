using System.ComponentModel.DataAnnotations;
using Backend.Models;

namespace Backend.DTOs;

public record TimetableSummaryResponse
{
    public required Guid Id { get; init; }
    public required string Name { get; init; }
    public required int Semester { get; init; }
    public required string AcademicYear { get; init; }
    public required DateTime CreatedAt { get; init; }
}

public record TimetableResponse : TimetableSummaryResponse
{
    public required List<TimetableModule> MetaData { get; init; }
}

public record TimetableDetailedResponse : TimetableResponse
{
    public required ProfileResponse Profile { get; init; }
}

/// <summary>A main timetable in a list, with everyone's classes in it so it can be drawn small.</summary>
public record TimetableOverviewResponse : TimetableSummaryResponse
{
    public required ProfileResponse Profile { get; init; }

    /// <summary>The main timetable first, then the copies other people made in its room.</summary>
    public required List<TimetableDetailedResponse> Timetables { get; init; }
}

public record CreateTimetableRequest
{
    [Required, MaxLength(TimetableLimits.NameLength)]
    public string Name { get; init; } = string.Empty;

    [Required, Range(1, 4, ErrorMessage = "Semester must be between 1 and 4")]
    public int Semester { get; init; }

    [Required]
    [RegularExpression("^[0-9]{4}-[0-9]{4}$", ErrorMessage = "AcademicYear must be in format YYYY-YYYY")]
    public string AcademicYear { get; init; } = string.Empty;

    [Required, MaxLength(TimetableLimits.MaxModules)]
    public required List<TimetableModule> MetaData { get; init; }
}

public record UpdateTimetableRequest
{
    [Required, MaxLength(TimetableLimits.NameLength)]
    public string Name { get; init; } = string.Empty;

    /// <summary>The full module list. Leave it out to keep the current one, for example when renaming.</summary>
    [MaxLength(TimetableLimits.MaxModules)]
    public IReadOnlyCollection<TimetableModule>? MetaData { get; init; }
}
