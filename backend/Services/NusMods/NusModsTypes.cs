using Backend.Models;

namespace Backend.Services.NusMods;

/// <param name="Weeks">
/// Teaching weeks, or for lessons given as a date range, week numbers counted from a fixed Monday.
/// Compare them with <see cref="NusModsParsing.WeeksOverlap"/>.
/// </param>
public record NusModsSession(
    string ClassNo,
    string LessonType,
    WeekDay Day,
    int StartMin,
    int EndMin,
    IReadOnlySet<int> Weeks
);

public record ModuleTimetable(string ModuleCode, IReadOnlyList<NusModsSession> Sessions);
