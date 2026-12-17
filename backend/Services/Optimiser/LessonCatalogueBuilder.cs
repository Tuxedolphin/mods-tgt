using Backend.DTOs;
using Backend.Models;
using Backend.Services.NusMods;

namespace Backend.Services.Optimiser;

public class LessonCatalogueBuilder(INusModsClient client)
{
    /// <summary>Looks up the classes each lesson could take. Recorded lessons are left out, as they fit anywhere.</summary>
    public async Task<(
        IReadOnlyList<LessonInput> Lessons,
        IReadOnlyList<SkippedLesson> Skipped
    )> BuildAsync(
        Guid userId,
        IEnumerable<TimetableModule> metaData,
        string academicYear,
        int semester,
        PreferencePayload preferences,
        bool movable
    )
    {
        var lessons = new List<LessonInput>();
        var skipped = new List<SkippedLesson>();

        foreach (
            var classes in metaData.Where(m => m.LessonType.Length > 0).GroupBy(m => (m.ModuleCode, m.LessonType))
        )
        {
            var stored = classes.First();
            var key = new LessonKey { ModuleCode = stored.ModuleCode, LessonType = stored.LessonType };
            // "Recorded" is about watching a class later, which nobody can do with one they teach
            var isTa = stored.IsTa == true;
            if (!isTa && preferences.Recorded.Contains(key))
                continue;

            var module = await client.GetModuleAsync(academicYear, semester, stored.ModuleCode);
            var options =
                module
                    ?.Sessions.Where(s => s.LessonType == stored.LessonType)
                    .GroupBy(s => s.ClassNo)
                    .Select(g => new LessonOption(g.Key, [.. g]))
                    .ToList() ?? [];

            var current = isTa ? Taught(classes, options) : options.Find(o => o.ClassNo == stored.LessonNo);
            if (current is null)
            {
                skipped.Add(new SkippedLesson(userId, stored.ModuleCode, stored.LessonType));
                continue;
            }

            var canMove = movable && !isTa && !preferences.Pinned.Contains(key);
            lessons.Add(
                new LessonInput(
                    stored.ModuleCode,
                    stored.LessonType,
                    current.ClassNo,
                    canMove ? options : [current]
                )
            );
        }

        return (lessons, skipped);
    }

    /// <summary>Everything someone teaches, as a single class that can't move, or null if none of it is listed.</summary>
    private static LessonOption? Taught(IEnumerable<TimetableModule> classes, List<LessonOption> options)
    {
        var sessions = options
            .SelectMany(o => o.Sessions)
            .Where(s => classes.Any(c => c.LessonNo == s.ClassNo && (c.Slot is null || c.Slot == SlotOf(s))))
            .ToList();
        return sessions.Count == 0
            ? null
            : new LessonOption(string.Join(", ", sessions.Select(s => s.ClassNo).Distinct()), sessions);
    }

    // The same text the frontend makes in slots.ts
    private static string SlotOf(NusModsSession session) =>
        $"{session.Day}|{NusModsParsing.ToHhmm(session.StartMin)}|{NusModsParsing.ToHhmm(session.EndMin)}";
}
