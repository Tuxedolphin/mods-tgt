using System.Text.Json;
using Backend.Data;
using Backend.DTOs;
using Backend.Exceptions;
using Backend.Models;
using Backend.Services.NusMods;
using Backend.Services.Rooms;
using Microsoft.EntityFrameworkCore;

namespace Backend.Services.Optimiser;

/// <summary>
/// Suggests how people in an open room could move their classes to share more of them. Only
/// suggests: the planner applies a suggestion as ordinary edits, with the usual permissions and undo.
/// </summary>
public class OptimiserService(
    AppDbContext context,
    IRoomTracker tracker,
    INusModsClient nusMods,
    LessonCatalogueBuilder catalogue,
    OptimiserPreferenceService preferenceService,
    SolverModelBuilder solver,
    OptimiserGate gate
)
{
    private const int MaxSolutions = 3;
    private const double TimeLimitSeconds = 6;
    private const int Workers = 2;
    private const int MaxFetches = 6;

    public async Task<PreferencePayload?> GetPreferencesAsync(Guid roomId, Guid userId)
    {
        RequireAccess(roomId, userId, a => a.CanView);
        return (await preferenceService.GetAsync(roomId, [userId])).GetValueOrDefault(userId);
    }

    public async Task SetPreferencesAsync(Guid roomId, Guid userId, PreferencePayload payload)
    {
        RequireAccess(roomId, userId, a => a.CanEdit);
        await preferenceService.SetAsync(roomId, userId, payload);
    }

    public async Task<SolveResponse> SolveAsync(
        Guid roomId,
        Guid callerId,
        SolveRequest request,
        CancellationToken ct = default
    )
    {
        RequireAccess(roomId, callerId, a => a.CanEdit);

        var (participants, classes, skipped, withoutPreferences) = await LoadAsync(roomId, callerId, request.Scope);
        if (!participants.Any(p => p.Movable && p.Lessons.Any(l => l.Options.Count > 1)))
            throw new BadRequestException("None of the classes here can move. Add modules, or unpin some.");

        var keptTimes = await context
            .KeptTimes.AsNoTracking()
            .Where(k => k.RoomId == roomId)
            .ToListAsync(ct);

        var solutions = await gate.RunAsync(
            () => solver.Solve(participants, keptTimes, request.Focus, MaxSolutions, TimeLimitSeconds, Workers, ct),
            ct
        );
        if (solutions.Count == 0)
            throw new ConflictException("That took too long to work out. Try again, or pin a few classes.");

        var response = new SolveResponse
        {
            Scope = request.Scope,
            RequestedBy = callerId,
            CreatedAt = DateTime.UtcNow,
            SharedBefore = SharedClasses(
                participants,
                (_, l) => l.Options.First(o => o.ClassNo == l.CurrentClassNo)
            ).Count,
            Solutions = [.. solutions.Select(s => Describe(s, participants, keptTimes))],
            Skipped = skipped,
            WithoutPreferences = withoutPreferences,
            BasedOn = new SolveBasis(classes, [.. keptTimes.Select(k => k.Id)]),
        };

        if (request.Scope == SolveScope.Everyone)
            await StoreAsync(roomId, response);

        return ForReader(response, callerId);
    }

    /// <summary>The latest suggestion made for everyone in the room.</summary>
    public async Task<SolveResponse> GetResultAsync(Guid roomId, Guid userId)
    {
        RequireAccess(roomId, userId, a => a.CanView);
        var row =
            await context.OptimiserResults.AsNoTracking().FirstOrDefaultAsync(r => r.RoomId == roomId)
            ?? throw new NotFoundException("Nobody has looked for a better fit here yet.");
        return ForReader(JsonSerializer.Deserialize<SolveResponse>(row.PayloadJson)!, userId);
    }

    private void RequireAccess(Guid roomId, Guid userId, Func<RoomAccess, bool> isAllowed)
    {
        if (!tracker.TryGetAccess(roomId, userId, out var access))
            throw new NotFoundException("Open the timetable first.");
        if (!isAllowed(access))
            throw new ForbiddenException("You do not have permission to do that in this room.");
    }

    private async Task<(
        List<ParticipantInput> Participants,
        Dictionary<Guid, IReadOnlyList<LessonClass>> Classes,
        List<SkippedLesson> Skipped,
        List<Guid> WithoutPreferences
    )> LoadAsync(Guid roomId, Guid callerId, SolveScope scope)
    {
        tracker.TryGetTimetablesInRoom(roomId, out var all);
        var main = all.FirstOrDefault(t => t.Id == roomId) ?? throw new NotFoundException("Room not found.");
        // The same pick as the planner, which shows one timetable per person
        var timetables = all.Where(t =>
                t.UserId is not null && t.Semester == main.Semester && t.AcademicYear == main.AcademicYear
            )
            .OrderBy(t => t.Id != roomId)
            .ThenBy(t => t.CreatedAt)
            .DistinctBy(t => t.UserId)
            .ToList();

        await PrefetchModulesAsync(timetables, main);
        var saved = await preferenceService.GetAsync(roomId, [.. timetables.Select(t => t.UserId!.Value)]);

        var participants = new List<ParticipantInput>();
        var skipped = new List<SkippedLesson>();
        var withoutPreferences = new List<Guid>();
        foreach (var timetable in timetables)
        {
            var userId = timetable.UserId!.Value;
            var movable = scope == SolveScope.Everyone || userId == callerId;
            if (!saved.TryGetValue(userId, out var preferences))
            {
                preferences = OptimiserPreferenceService.Defaults;
                if (movable)
                    withoutPreferences.Add(userId);
            }

            var (lessons, left) = await catalogue.BuildAsync(
                userId,
                timetable.MetaData,
                main.AcademicYear,
                main.Semester,
                preferences,
                movable
            );
            skipped.AddRange(left);
            participants.Add(new ParticipantInput(userId, timetable.Id, movable, preferences, lessons));
        }
        var classes = timetables.ToDictionary(
            t => t.Id,
            t =>
                (IReadOnlyList<LessonClass>)
                    [.. t.MetaData.Select(m => new LessonClass(m.ModuleCode, m.LessonType, m.LessonNo, m.Slot))]
        );
        return (participants, classes, skipped, withoutPreferences);
    }

    // Friends take the same modules, so fetching the distinct set first saves most of the waiting
    private async Task PrefetchModulesAsync(List<RoomTimetable> timetables, RoomTimetable main)
    {
        using var throttle = new SemaphoreSlim(MaxFetches);
        await Task.WhenAll(
            timetables
                .SelectMany(t => t.MetaData.Select(m => m.ModuleCode))
                .Distinct()
                .Select(async code =>
                {
                    await throttle.WaitAsync();
                    try
                    {
                        await nusMods.GetModuleAsync(main.AcademicYear, main.Semester, code);
                    }
                    finally
                    {
                        throttle.Release();
                    }
                })
        );
    }

    private static SuggestedTimetables Describe(
        Solution solution,
        List<ParticipantInput> participants,
        List<KeptTime> keptTimes
    )
    {
        LessonOption Chosen(ParticipantInput p, LessonInput l) =>
            solution.Assignment[(p.UserId, l.ModuleCode, l.LessonType)];

        var movable = participants.Where(p => p.Movable).ToList();
        return new SuggestedTimetables(
            SharedClasses(participants, Chosen),
            [
                .. movable.SelectMany(p =>
                    p.Lessons.Where(l => Chosen(p, l).ClassNo != l.CurrentClassNo)
                        .Select(l => new LessonChange(
                            p.UserId,
                            p.TimetableId,
                            l.ModuleCode,
                            l.LessonType,
                            l.CurrentClassNo,
                            Chosen(p, l).ClassNo
                        ))
                ),
            ],
            [
                .. movable.SelectMany(p =>
                    TimetableRules.Issues(
                        p.UserId,
                        p.Preferences,
                        [.. p.Lessons.Select(l => (l, Chosen(p, l)))],
                        keptTimes
                    )
                ),
            ]
        );
    }

    private static List<SharedClass> SharedClasses(
        List<ParticipantInput> participants,
        Func<ParticipantInput, LessonInput, LessonOption> optionOf
    ) =>
        [
            .. participants
                .SelectMany(p =>
                    p.Lessons.SelectMany(l =>
                        optionOf(p, l).ClassNos.Select(no => (p.UserId, l.ModuleCode, l.LessonType, ClassNo: no))
                    )
                )
                .GroupBy(x => (x.ModuleCode, x.LessonType, x.ClassNo))
                .Where(g => g.Count() > 1)
                .Select(g => new SharedClass(
                    g.Key.ModuleCode,
                    g.Key.LessonType,
                    g.Key.ClassNo,
                    [.. g.Select(x => x.UserId)]
                )),
        ];

    /// <summary>Leaves out what others' preferences are; clashes and kept times show on the grid anyway.</summary>
    internal static SolveResponse ForReader(SolveResponse response, Guid readerId) =>
        response with
        {
            Solutions =
            [
                .. response.Solutions.Select(s => s with
                {
                    Issues =
                    [
                        .. s.Issues.Where(i =>
                            i.UserId == readerId || i.Kind is IssueKind.Clash or IssueKind.KeptTime
                        ),
                    ],
                }),
            ],
        };

    private async Task StoreAsync(Guid roomId, SolveResponse response)
    {
        var payload = JsonSerializer.Serialize(response);
        await context.UpsertAsync(
            () =>
                context
                    .OptimiserResults.Where(r => r.RoomId == roomId)
                    .ExecuteUpdateAsync(set => set.SetProperty(r => r.PayloadJson, payload)),
            () => new OptimiserResult { RoomId = roomId, PayloadJson = payload }
        );
    }
}
