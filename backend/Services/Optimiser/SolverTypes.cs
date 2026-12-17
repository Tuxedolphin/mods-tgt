using Backend.Models;
using Backend.Services.NusMods;

namespace Backend.Services.Optimiser;

public record LessonOption(string ClassNo, IReadOnlyList<NusModsSession> Sessions)
{
    /// <summary>The classes attended: several when someone teaches them, otherwise the one.</summary>
    public IReadOnlyList<string> ClassNos { get; } = [.. Sessions.Select(s => s.ClassNo).Distinct()];
}

/// <param name="Options">Every class the lesson may take; just the current one if it can't move.</param>
public record LessonInput(
    string ModuleCode,
    string LessonType,
    string CurrentClassNo,
    IReadOnlyList<LessonOption> Options
);

/// <param name="Movable">
/// Off for people whose timetable is only there to match against: their own clashes and
/// preferences are not the solver's to fix.
/// </param>
public record ParticipantInput(
    Guid UserId,
    Guid TimetableId,
    bool Movable,
    PreferencePayload Preferences,
    IReadOnlyList<LessonInput> Lessons
);
