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

        foreach (var stored in metaData.DistinctBy(m => (m.ModuleCode, m.LessonType)))
        {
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
}
