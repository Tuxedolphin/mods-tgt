using System.Text.Json;
using Backend.Models;

namespace Backend.Services.NusMods;

public static class NusModsParsing
{
    private static readonly IReadOnlySet<int> AllTeachingWeeks = new HashSet<int>(
        Enumerable.Range(1, 13)
    );

    public static int ParseTimeToMinutes(string hhmm) =>
        int.Parse(hhmm[..2]) * 60 + int.Parse(hhmm[2..]);

    public static string ToHhmm(int minutes) => $"{minutes / 60:00}{minutes % 60:00}";

    // Comfortably above any teaching week, so the two kinds of week can be told apart
    private const int FirstDatedWeek = 1000;
    private static readonly DateOnly DatedWeekEpoch = new(2000, 1, 3);

    /// <summary>
    /// Weeks come as a plain array of teaching weeks, or as a <c>{start, end}</c> date range with either
    /// a <c>weekInterval</c> or the <c>weeks</c> it runs in, counted from its start.
    /// </summary>
    public static IReadOnlySet<int> ParseWeeks(JsonElement weeks)
    {
        if (weeks.ValueKind == JsonValueKind.Array)
            return weeks.EnumerateArray().Select(w => w.GetInt32()).ToHashSet();

        if (DatedWeek(weeks, "start") is not { } start || DatedWeek(weeks, "end") is not { } end)
            return AllTeachingWeeks;

        if (weeks.TryGetProperty("weeks", out var listed) && listed.ValueKind == JsonValueKind.Array)
            return listed.EnumerateArray().Select(w => start + w.GetInt32() - 1).ToHashSet();

        var interval = weeks.TryGetProperty("weekInterval", out var every) ? Math.Max(1, every.GetInt32()) : 1;
        return Enumerable.Range(start, Math.Max(1, end - start + 1)).Where(w => (w - start) % interval == 0).ToHashSet();
    }

    private static int? DatedWeek(JsonElement range, string property) =>
        range.TryGetProperty(property, out var value) && DateOnly.TryParse(value.GetString(), out var date)
            ? FirstDatedWeek + (date.DayNumber - DatedWeekEpoch.DayNumber) / 7
            : null;

    /// <summary>Whether two lessons share a week; assumed so when only one of them has dates.</summary>
    public static bool WeeksOverlap(IReadOnlySet<int> a, IReadOnlySet<int> b) =>
        a.Any(w => w >= FirstDatedWeek) != b.Any(w => w >= FirstDatedWeek) || a.Overlaps(b);

    public static ModuleTimetable ParseModule(string moduleCode, int semester, JsonDocument doc)
    {
        var sessions = new List<NusModsSession>();

        if (doc.RootElement.TryGetProperty("semesterData", out var semesters))
        {
            foreach (var sem in semesters.EnumerateArray())
            {
                if (sem.GetProperty("semester").GetInt32() != semester)
                    continue;

                foreach (var lesson in sem.GetProperty("timetable").EnumerateArray())
                {
                    sessions.Add(
                        new NusModsSession(
                            lesson.GetProperty("classNo").GetString()!,
                            lesson.GetProperty("lessonType").GetString()!,
                            Enum.Parse<WeekDay>(lesson.GetProperty("day").GetString()!),
                            ParseTimeToMinutes(lesson.GetProperty("startTime").GetString()!),
                            ParseTimeToMinutes(lesson.GetProperty("endTime").GetString()!),
                            ParseWeeks(lesson.GetProperty("weeks"))
                        )
                    );
                }
            }
        }

        return new ModuleTimetable(moduleCode, sessions);
    }
}
