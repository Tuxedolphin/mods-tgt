using Backend.DTOs;
using Backend.Models;
using Backend.Services.NusMods;

namespace Backend.Services.Optimiser;

/// <summary>What counts as a clash, shared by the solver and by the explanation of its answer.</summary>
public static class TimetableRules
{
    public static readonly int[] LunchHours = [11, 12, 13];

    public static bool Clash(IReadOnlyList<NusModsSession> a, IReadOnlyList<NusModsSession> b) =>
        a.Any(x =>
            b.Any(y =>
                x.Day == y.Day
                && x.StartMin < y.EndMin
                && y.StartMin < x.EndMin
                && NusModsParsing.WeeksOverlap(x.Weeks, y.Weeks)
            )
        );

    public static bool Overlaps(IReadOnlyList<NusModsSession> sessions, KeptTime kept) =>
        sessions.Any(s => s.Day == kept.Day && s.StartMin < kept.End && kept.Start < s.EndMin);

    /// <summary>Everything one person asked for that their suggested classes still go against.</summary>
    public static IEnumerable<SolutionIssue> Issues(
        Guid userId,
        PreferencePayload preferences,
        IReadOnlyList<(LessonInput Lesson, LessonOption Option)> classes,
        IReadOnlyList<KeptTime> keptTimes
    )
    {
        for (var i = 0; i < classes.Count; i++)
        {
            var (lesson, option) = classes[i];
            SolutionIssue Issue(IssueKind kind, string? detail = null) =>
                new(kind, userId, lesson.ModuleCode, lesson.LessonType, detail);

            foreach (var (other, otherOption) in classes.Skip(i + 1))
                if (Clash(option.Sessions, otherOption.Sessions))
                    yield return Issue(
                        IssueKind.Clash,
                        $"{other.ModuleCode} {other.LessonType.ToLowerInvariant()}"
                    );

            foreach (var label in keptTimes.Where(k => Overlaps(option.Sessions, k)).Select(k => k.Label).Distinct())
                yield return Issue(IssueKind.KeptTime, label);

            foreach (var day in option.Sessions.Select(s => s.Day).Distinct().Where(preferences.DaysOff.Contains))
                yield return Issue(IssueKind.DayOff, day.ToString());

            if (option.Sessions.Any(s => s.StartMin < preferences.EarliestStart))
                yield return Issue(IssueKind.TooEarly);
            if (option.Sessions.Any(s => s.EndMin > preferences.LatestEnd))
                yield return Issue(IssueKind.TooLate);
        }
    }
}
