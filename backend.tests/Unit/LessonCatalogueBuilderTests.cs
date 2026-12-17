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
}
