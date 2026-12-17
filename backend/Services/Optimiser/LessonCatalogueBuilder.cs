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

        foreach (var classes in metaData.GroupBy(m => (m.ModuleCode, m.LessonType)))
        {
            var stored = classes.First();
            var key = new LessonKey { ModuleCode = stored.ModuleCode, LessonType = stored.LessonType };
            if (preferences.Recorded.Contains(key))
                continue;

            var module = await client.GetModuleAsync(academicYear, semester, stored.ModuleCode);
            var options =
                module
                    ?.Sessions.Where(s => s.LessonType == stored.LessonType)
                    .GroupBy(s => s.ClassNo)
                    .Select(g => new LessonOption(g.Key, [.. g]))
                    .ToList() ?? [];

            if (stored.IsTa == true)
            {
                var taught = options
                    .SelectMany(o => o.Sessions)
                    .Where(s => classes.Any(c => c.LessonNo == s.ClassNo && (c.Slot is null || c.Slot == SlotOf(s))))
                    .ToList();
                if (taught.Count == 0)
                {
                    skipped.Add(new SkippedLesson(userId, stored.ModuleCode, stored.LessonType));
                    continue;
                }

                // Someone teaches every one of these, so they count as a single class that can't move
                var name = string.Join(", ", classes.Select(c => c.LessonNo).Distinct());
                lessons.Add(new LessonInput(stored.ModuleCode, stored.LessonType, name, [new LessonOption(name, taught)]));
                continue;
            }

            var current = options.Find(o => o.ClassNo == stored.LessonNo);
            if (current is null)
            {
                skipped.Add(new SkippedLesson(userId, stored.ModuleCode, stored.LessonType));
                continue;
            }

            lessons.Add(
                new LessonInput(
                    stored.ModuleCode,
                    stored.LessonType,
                    stored.LessonNo,
                    movable && !preferences.Pinned.Contains(key) ? options : [current]
                )
            );
        }

        return (lessons, skipped);
    }

    // The same text the frontend makes in slots.ts
    private static string SlotOf(NusModsSession session) =>
        $"{session.Day}|{Clock(session.StartMin)}|{Clock(session.EndMin)}";

    private static string Clock(int minutes) => $"{minutes / 60:D2}{minutes % 60:D2}";
}
