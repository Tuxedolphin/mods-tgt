using Backend.Data;
using Backend.DTOs;
using Backend.Exceptions;
using Backend.Models;
using Backend.Services.NusMods;
using Backend.Services.Optimiser;
using Backend.Services.Rooms;
using NSubstitute;
using Shouldly;

namespace Backend.Tests.Services;

[Collection(nameof(ServiceTestCollection))]
public class OptimiserServiceTests : IAsyncLifetime
{
    private readonly DatabaseFixture _db;
    private readonly AppDbContext _context;
    private readonly INusModsClient _nusMods = Substitute.For<INusModsClient>();
    private readonly RoomTracker _tracker = new();
    private readonly OptimiserService _service;

    private Guid _owner;
    private Guid _friend;
    private Guid _viewer;
    private Guid _room;

    public OptimiserServiceTests(DatabaseFixture db)
    {
        _db = db;
        _context = db.CreateContext();
        _service = new OptimiserService(
            _context,
            _tracker,
            _nusMods,
            new LessonCatalogueBuilder(_nusMods),
            new OptimiserPreferenceService(_context),
            new SolverModelBuilder(),
            new OptimiserGate()
        );
    }

    public async Task InitializeAsync()
    {
        await _db.ResetAsync();
        _owner = await _context.SeedProfileAsync();
        _friend = await _context.SeedProfileAsync();
        _viewer = await _context.SeedProfileAsync();
        _room = await _context.SeedRoomAsync();
        _nusMods
            .GetModuleAsync("2026-2027", 1, "CS2100")
            .Returns(
                new ModuleTimetable("CS2100", [Session("T01", WeekDay.Monday), Session("T02", WeekDay.Tuesday)])
            );
    }

    public async Task DisposeAsync() => await _context.DisposeAsync();

    private static NusModsSession Session(string classNo, WeekDay day) =>
        new(classNo, "Tutorial", day, 600, 660, new HashSet<int>(Enumerable.Range(1, 13)));

    private static TimetableModule Module(string code, string lessonNo) =>
        new()
        {
            ModuleCode = code,
            LessonNo = lessonNo,
            LessonType = "Tutorial",
            Colour = "#123456",
        };

    private RoomTimetable Timetable(Guid id, Guid userId, params TimetableModule[] modules) =>
        new()
        {
            Id = id,
            UserId = userId,
            Name = "Test",
            Semester = 1,
            AcademicYear = "2026-2027",
            MetaData = modules,
            RoomId = _room,
            CreatedAt = DateTime.UtcNow,
        };

    private void OpenRoom(TimetableModule[]? owner = null, TimetableModule[]? friend = null) =>
        _tracker.SetRoom(
            _room,
            new RoomInit(
                [_friend],
                [_viewer],
                [
                    Timetable(_room, _owner, owner ?? [Module("CS2100", "T01")]),
                    Timetable(Guid.NewGuid(), _friend, friend ?? [Module("CS2100", "T02")]),
                ]
            )
        );

    private static SolveRequest For(SolveScope scope) => new() { Scope = scope };

    [Fact]
    public async Task SolveAsync_JustMe_ChangesOnlyTheCallersTimetable()
    {
        OpenRoom();

        var response = await _service.SolveAsync(_room, _owner, For(SolveScope.Me));

        response.SharedBefore.ShouldBe(0);
        var best = response.Solutions[0];
        best.Changes.ShouldBe([new LessonChange(_owner, _room, "CS2100", "Tutorial", "T01", "T02")]);
        best.SharedClasses.ShouldHaveSingleItem().UserIds.ShouldBe([_owner, _friend], ignoreOrder: true);
        response.WithoutPreferences.ShouldBe([_owner]);
        response.BasedOn.Timetables[_room].ShouldBe([new LessonClass("CS2100", "Tutorial", "T01")]);
        await Should.ThrowAsync<NotFoundException>(() => _service.GetResultAsync(_room, _friend));
    }

    [Fact]
    public async Task SolveAsync_JoiningOneOfTheClassesSomeoneTeaches_IsShared()
    {
        _nusMods
            .GetModuleAsync("2026-2027", 1, "CS2100")
            .Returns(
                new ModuleTimetable(
                    "CS2100",
                    [
                        Session("T01", WeekDay.Monday),
                        Session("T02", WeekDay.Tuesday),
                        Session("T03", WeekDay.Wednesday),
                    ]
                )
            );
        OpenRoom(
            owner: [Module("CS2100", "T02") with { IsTa = true }, Module("CS2100", "T03") with { IsTa = true }],
            friend: [Module("CS2100", "T01")]
        );

        var response = await _service.SolveAsync(_room, _friend, For(SolveScope.Me));

        response.SharedBefore.ShouldBe(0);
        var shared = response.Solutions[0].SharedClasses.ShouldHaveSingleItem();
        shared.ClassNo.ShouldBeOneOf("T02", "T03");
        shared.UserIds.ShouldBe([_owner, _friend], ignoreOrder: true);
    }

    [Fact]
    public async Task SolveAsync_Everyone_IsKeptForTheOthersToOpen()
    {
        OpenRoom();

        await _service.SolveAsync(_room, _owner, For(SolveScope.Everyone));
        await _service.SolveAsync(_room, _owner, For(SolveScope.Everyone));

        var stored = await _service.GetResultAsync(_room, _viewer);
        stored.RequestedBy.ShouldBe(_owner);
        stored.Solutions[0].Changes.Count.ShouldBe(1);
    }

    [Fact]
    public async Task SolveAsync_UnavoidableConflicts_AreExplained()
    {
        OpenRoom(owner: [Module("CS2100", "T01"), Module("CS2101", "T01")]);
        _nusMods
            .GetModuleAsync("2026-2027", 1, "CS2101")
            .Returns(new ModuleTimetable("CS2101", [Session("T01", WeekDay.Monday)]));
        _context.KeptTimes.Add(
            new KeptTime
            {
                Id = Guid.NewGuid(),
                RoomId = _room,
                Kind = KeptTimeKind.Study,
                Label = "Study session",
                Day = WeekDay.Monday,
                Start = 600,
                End = 720,
            }
        );
        await _context.SaveChangesAsync();

        var response = await _service.SolveAsync(_room, _owner, For(SolveScope.Me));

        response
            .Solutions[0]
            .Issues.ShouldBe([
                new SolutionIssue(IssueKind.KeptTime, _owner, "CS2101", "Tutorial", "Study session"),
            ]);
    }

    [Fact]
    public async Task GetResultAsync_HidesWhatOthersPrefer()
    {
        OpenRoom(friend: [Module("CS2100", "T02"), Module("CS2101", "T01")]);
        _nusMods
            .GetModuleAsync("2026-2027", 1, "CS2101")
            .Returns(new ModuleTimetable("CS2101", [Session("T01", WeekDay.Friday)]));
        await _service.SetPreferencesAsync(
            _room,
            _friend,
            new PreferencePayload { DaysOff = [WeekDay.Friday] }
        );

        var response = await _service.SolveAsync(_room, _owner, For(SolveScope.Everyone));

        response.Solutions.ShouldAllBe(s => s.Issues.Count == 0);
        (await _service.GetResultAsync(_room, _friend))
            .Solutions[0]
            .Issues.ShouldHaveSingleItem()
            .Kind.ShouldBe(IssueKind.DayOff);
    }

    [Fact]
    public async Task SolveAsync_ModuleGoneFromNusMods_SolvesTheRest()
    {
        OpenRoom(owner: [Module("CS2100", "T01"), Module("OLD1000", "T01")]);

        var response = await _service.SolveAsync(_room, _owner, For(SolveScope.Me));

        response.Skipped.ShouldBe([new SkippedLesson(_owner, "OLD1000", "Tutorial")]);
        response.Solutions[0].Changes.Count.ShouldBe(1);
    }

    [Fact]
    public async Task SolveAsync_NothingCanMove_SaysSo()
    {
        OpenRoom(owner: []);
        await Should.ThrowAsync<BadRequestException>(() =>
            _service.SolveAsync(_room, _owner, For(SolveScope.Me))
        );
    }

    [Fact]
    public async Task SolveAsync_Cancelled_IsNotKept()
    {
        OpenRoom();
        using var cancelled = new CancellationTokenSource();
        cancelled.Cancel();

        await Should.ThrowAsync<OperationCanceledException>(() =>
            _service.SolveAsync(_room, _owner, For(SolveScope.Everyone), cancelled.Token)
        );
        await Should.ThrowAsync<NotFoundException>(() => _service.GetResultAsync(_room, _owner));
    }

    [Fact]
    public async Task Access_FollowsTheRoom()
    {
        await Should.ThrowAsync<NotFoundException>(() =>
            _service.SolveAsync(_room, _owner, For(SolveScope.Me))
        );

        OpenRoom();
        await Should.ThrowAsync<ForbiddenException>(() =>
            _service.SolveAsync(_room, _viewer, For(SolveScope.Everyone))
        );
        await Should.ThrowAsync<ForbiddenException>(() =>
            _service.GetPreferencesAsync(_room, Guid.NewGuid())
        );
    }
}
