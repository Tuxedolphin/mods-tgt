using System.ComponentModel.DataAnnotations;

namespace Backend.DTOs;

public enum SolveScope
{
    /// <summary>Only the caller's classes may move.</summary>
    Me,
    Everyone,
}

public enum SolveFocus
{
    /// <summary>Weigh sharing classes against everyone's preferences.</summary>
    Balanced,

    /// <summary>Share as many classes as possible.</summary>
    Together,
}

public record SolveRequest
{
    [EnumDataType(typeof(SolveScope))]
    public required SolveScope Scope { get; init; }

    [EnumDataType(typeof(SolveFocus))]
    public SolveFocus Focus { get; init; }
}

public record LessonChange(
    Guid UserId,
    Guid TimetableId,
    string ModuleCode,
    string LessonType,
    string From,
    string To
);

public record SharedClass(
    string ModuleCode,
    string LessonType,
    string ClassNo,
    IReadOnlyList<Guid> UserIds
);

public enum IssueKind
{
    /// <summary>Overlaps another class, named in <see cref="SolutionIssue.Detail"/>.</summary>
    Clash,

    /// <summary>Overlaps a time the room keeps free, named in <see cref="SolutionIssue.Detail"/>.</summary>
    KeptTime,
    DayOff,
    TooEarly,
    TooLate,
}

/// <summary>Something a suggestion couldn't avoid.</summary>
public record SolutionIssue(
    IssueKind Kind,
    Guid UserId,
    string ModuleCode,
    string LessonType,
    string? Detail = null
);

public record SuggestedTimetables(
    IReadOnlyList<SharedClass> SharedClasses,
    IReadOnlyList<LessonChange> Changes,
    IReadOnlyList<SolutionIssue> Issues
);

/// <summary>A lesson left as it is because NUSMods doesn't list the module or the class any more.</summary>
public record SkippedLesson(Guid UserId, string ModuleCode, string LessonType);

public record LessonClass(string ModuleCode, string LessonType, string ClassNo, string? Slot = null);

/// <summary>What a suggestion was worked out from, so a reader can tell whether it still holds.</summary>
/// <param name="Timetables">Each timetable's classes, by timetable id.</param>
/// <param name="KeptTimes">Ids of the times the room kept free.</param>
public record SolveBasis(
    IReadOnlyDictionary<Guid, IReadOnlyList<LessonClass>> Timetables,
    IReadOnlyList<Guid> KeptTimes
);

public record SolveResponse
{
    public required SolveScope Scope { get; init; }
    public required Guid RequestedBy { get; init; }
    public required DateTime CreatedAt { get; init; }

    /// <summary>Classes at least two people already share.</summary>
    public required int SharedBefore { get; init; }

    /// <summary>Best first. Never empty: what can't be satisfied is listed in each one's issues.</summary>
    public required IReadOnlyList<SuggestedTimetables> Solutions { get; init; }
    public required IReadOnlyList<SkippedLesson> Skipped { get; init; }

    /// <summary>People whose classes could move but who haven't said what they prefer.</summary>
    public required IReadOnlyList<Guid> WithoutPreferences { get; init; }
    public required SolveBasis BasedOn { get; init; }
}
