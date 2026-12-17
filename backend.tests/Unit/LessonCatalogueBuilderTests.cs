using System.ComponentModel.DataAnnotations;
using Backend.DTOs;
using Backend.Models;
using Backend.Services.NusMods;
using Backend.Services.Optimiser;
using NSubstitute;
using Shouldly;

namespace Backend.Tests.Unit;

public class LessonCatalogueBuilderTests
{
    private readonly INusModsClient _client = Substitute.For<INusModsClient>();
    private static readonly Guid User = Guid.NewGuid();

    private static NusModsSession Session(string classNo, string type = "Tutorial") =>
        new(classNo, type, WeekDay.Monday, 600, 660, new HashSet<int> { 1, 2, 3 });

    private Task<(IReadOnlyList<LessonInput> Lessons, IReadOnlyList<SkippedLesson> Skipped)> BuildAsync(
        string classNo = "T01",
        PreferencePayload? preferences = null,
        bool movable = true
    ) =>
        new LessonCatalogueBuilder(_client).BuildAsync(
            User,
            [
                new TimetableModule
                {
                    ModuleCode = "CS2100",
                    LessonNo = classNo,
                    LessonType = "Tutorial",
                    Colour = "#ff0000",
                },
            ],
            "2026-2027",
            1,
            preferences ?? new PreferencePayload(),
            movable
        );

    private void SetupModule(params NusModsSession[] sessions) =>
        _client.GetModuleAsync("2026-2027", 1, "CS2100").Returns(new ModuleTimetable("CS2100", sessions));

    private static readonly LessonKey Tutorial = new() { ModuleCode = "CS2100", LessonType = "Tutorial" };

    [Fact]
    public async Task BuildAsync_OffersEveryClassOfTheSameType()
    {
        SetupModule(Session("T01"), Session("T01"), Session("T02"), Session("L1", "Lecture"));

        var lesson = (await BuildAsync("T02")).Lessons.ShouldHaveSingleItem();

        lesson.CurrentClassNo.ShouldBe("T02");
        lesson.Options.Select(o => o.ClassNo).ShouldBe(["T01", "T02"]);
        lesson.Options[0].Sessions.Count.ShouldBe(2);
    }

    [Fact]
    public async Task BuildAsync_PinnedOrFixed_OffersOnlyTheCurrentClass()
    {
        SetupModule(Session("T01"), Session("T02"));

        foreach (
            var (lessons, _) in new[]
            {
                await BuildAsync(preferences: new PreferencePayload { Pinned = [Tutorial] }),
                await BuildAsync(movable: false),
            }
        )
            lessons.Single().Options.Single().ClassNo.ShouldBe("T01");
    }

    [Fact]
    public async Task BuildAsync_ModuleWithoutClasses_IsLeftOutQuietly()
    {
        var (lessons, skipped) = await new LessonCatalogueBuilder(_client).BuildAsync(
            User,
            [new TimetableModule { ModuleCode = "CS2101", LessonNo = "", LessonType = "" }],
            "2026-2027",
            1,
            new PreferencePayload(),
            movable: true
        );

        lessons.ShouldBeEmpty();
        skipped.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("", "", true)]
    [InlineData("Tutorial", "T01", true)]
    [InlineData("Tutorial", "", false)]
    [InlineData("", "T01", false)]
    public void TimetableModule_NeedsAWholeClassOrNone(string lessonType, string lessonNo, bool valid)
    {
        var module = new TimetableModule { ModuleCode = "CS2101", LessonType = lessonType, LessonNo = lessonNo };
        Validator.TryValidateObject(module, new ValidationContext(module), null, true).ShouldBe(valid);
    }

    [Fact]
    public async Task BuildAsync_Recorded_IsLeftOut()
    {
        SetupModule(Session("T01"));

        var (lessons, skipped) = await BuildAsync(preferences: new PreferencePayload { Recorded = [Tutorial] });

        lessons.ShouldBeEmpty();
        skipped.ShouldBeEmpty();
    }

    [Fact]
    public async Task BuildAsync_UnknownModuleOrClass_IsSkipped()
    {
        var expected = new SkippedLesson(User, "CS2100", "Tutorial");
        (await BuildAsync()).Skipped.ShouldBe([expected]);

        SetupModule(Session("T01"));
        (await BuildAsync("T99")).Skipped.ShouldBe([expected]);
    }

    [Fact]
    public async Task BuildAsync_Teaching_CombinesTheMeetingsTaughtIntoOneFixedClass()
    {
        SetupModule(
            Session("T01"),
            Session("T01") with { Day = WeekDay.Friday, StartMin = 480, EndMin = 540 },
            Session("T02"),
            Session("T03")
        );
        TimetableModule Taught(string classNo, string? slot) =>
            new()
            {
                ModuleCode = "CS2100",
                LessonType = "Tutorial",
                LessonNo = classNo,
                IsTa = true,
                Slot = slot,
            };

        var (lessons, skipped) = await new LessonCatalogueBuilder(_client).BuildAsync(
            User,
            [Taught("T01", "Friday|0800|0900"), Taught("T02", null)],
            "2026-2027",
            1,
            // Left over from when the module was taken rather than taught
            new PreferencePayload { Recorded = [Tutorial] },
            movable: true
        );

        skipped.ShouldBeEmpty();
        lessons
            .ShouldHaveSingleItem()
            .Options.ShouldHaveSingleItem()
            .Sessions.Select(s => (s.ClassNo, s.Day))
            .ShouldBe([("T01", WeekDay.Friday), ("T02", WeekDay.Monday)]);
    }
}
