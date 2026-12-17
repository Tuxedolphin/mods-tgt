using Backend.DTOs;
using Backend.Models;
using Backend.Services.NusMods;
using Backend.Services.Optimiser;
using Shouldly;

namespace Backend.Tests.Unit;

public class SolverModelBuilderTests
{
    private static readonly IReadOnlySet<int> AllWeeks = new HashSet<int>(Enumerable.Range(1, 13));
    private static readonly IReadOnlySet<int> OddWeeks = new HashSet<int> { 1, 3, 5, 7, 9, 11, 13 };
    private static readonly IReadOnlySet<int> EvenWeeks = new HashSet<int> { 2, 4, 6, 8, 10, 12 };

    private static readonly Guid A = Guid.NewGuid();
    private static readonly Guid B = Guid.NewGuid();
    private static readonly PreferencePayload None = new();

    private static LessonOption Option(
        string classNo,
        WeekDay day,
        int start,
        int end,
        IReadOnlySet<int>? weeks = null
    ) => new(classNo, [new NusModsSession(classNo, "Tutorial", day, start, end, weeks ?? AllWeeks)]);

    private static LessonInput Lesson(string module, params LessonOption[] options) =>
        new(module, "Tutorial", options[0].ClassNo, options);

    private static ParticipantInput Person(Guid id, PreferencePayload preferences, params LessonInput[] lessons) =>
        new(id, Guid.NewGuid(), true, preferences, lessons);

    private static KeptTime Kept(WeekDay day, int start, int end) =>
        new()
        {
            Id = Guid.NewGuid(),
            RoomId = Guid.NewGuid(),
            Kind = KeptTimeKind.Lunch,
            Label = "Lunch",
            Day = day,
            Start = start,
            End = end,
        };

    private static IReadOnlyList<Solution> Solve(
        ParticipantInput[] people,
        KeptTime[]? kept = null,
        SolveFocus focus = SolveFocus.Balanced,
        int max = 1
    ) => new SolverModelBuilder().Solve(people, kept ?? [], focus, max, 5, 1);

    private static string ClassOf(Solution solution, Guid user, string module) =>
        solution.Assignment[(user, module, "Tutorial")].ClassNo;

    private static readonly LessonOption Monday10 = Option("T01", WeekDay.Monday, 600, 660);
    private static readonly LessonOption Tuesday10 = Option("T02", WeekDay.Tuesday, 600, 660);

    [Fact]
    public void Solve_SameModule_PicksTheSameClass()
    {
        var solution = Solve([
                Person(A, None, Lesson("CS2100", Monday10, Tuesday10)),
                Person(B, None, Lesson("CS2100", Tuesday10, Monday10)),
            ])
            .ShouldHaveSingleItem();

        ClassOf(solution, A, "CS2100").ShouldBe(ClassOf(solution, B, "CS2100"));
    }

    [Fact]
    public void Solve_FixedFriend_MovesOnlyTheOtherPerson()
    {
        var friend = new ParticipantInput(B, Guid.NewGuid(), false, None, [Lesson("CS2100", Tuesday10)]);

        var solution = Solve([Person(A, None, Lesson("CS2100", Monday10, Tuesday10)), friend]).Single();

        ClassOf(solution, A, "CS2100").ShouldBe("T02");
        ClassOf(solution, B, "CS2100").ShouldBe("T02");
    }

    [Fact]
    public void Solve_FixedFriendClashesAndBreaksTheirOwnDayOff_StillSolves()
    {
        var friend = new ParticipantInput(
            B,
            Guid.NewGuid(),
            false,
            new PreferencePayload { DaysOff = [WeekDay.Monday] },
            [Lesson("CS2100", Monday10), Lesson("CS2101", Monday10)]
        );

        Solve([Person(A, None, Lesson("CS2100", Tuesday10, Monday10)), friend])
            .Select(s => ClassOf(s, A, "CS2100"))
            .ShouldBe(["T01"]);
    }

    [Fact]
    public void Solve_Clash_IsAvoidedEvenWhenItCostsASharedClass()
    {
        var friend = new ParticipantInput(B, Guid.NewGuid(), false, None, [Lesson("CS2100", Monday10)]);

        var solution = Solve(
                [Person(A, None, Lesson("CS2100", Monday10, Tuesday10), Lesson("CS2101", Monday10)), friend],
                focus: SolveFocus.Together
            )
            .Single();

        ClassOf(solution, A, "CS2100").ShouldBe("T02");
    }

    [Fact]
    public void Solve_UnavoidableClash_StillAnswers() =>
        Solve([Person(A, None, Lesson("CS2100", Monday10), Lesson("CS2101", Monday10))]).Count.ShouldBe(1);

    [Fact]
    public void Solve_AlternatingWeeks_AreNotAClash()
    {
        var odd = Option("T01", WeekDay.Monday, 600, 660, OddWeeks);
        var even = Option("V01", WeekDay.Monday, 600, 660, EvenWeeks);
        var apart = Option("V02", WeekDay.Friday, 600, 660, EvenWeeks);

        var solution = Solve([Person(A, None, Lesson("CS2100", odd), Lesson("CS2101", even, apart))]).Single();

        ClassOf(solution, A, "CS2101").ShouldBe("V01");
    }

    [Fact]
    public void Solve_KeptTime_IsLeftFreeWhenPossible()
    {
        var kept = Kept(WeekDay.Monday, 630, 720);

        ClassOf(Solve([Person(A, None, Lesson("CS2100", Monday10, Tuesday10))], [kept]).Single(), A, "CS2100")
            .ShouldBe("T02");
        ClassOf(Solve([Person(A, None, Lesson("CS2100", Monday10))], [kept]).Single(), A, "CS2100")
            .ShouldBe("T01");
    }

    [Fact]
    public void Solve_DayOff_IsAvoided() =>
        ClassOf(
                Solve([
                        Person(
                            A,
                            new PreferencePayload { DaysOff = [WeekDay.Monday] },
                            Lesson("CS2100", Monday10, Tuesday10)
                        ),
                    ])
                    .Single(),
                A,
                "CS2100"
            )
            .ShouldBe("T02");

    [Fact]
    public void Solve_PreferredHours_AvoidEarlyAndLateClasses()
    {
        var preferences = new PreferencePayload { EarliestStart = 540, LatestEnd = 1080 };
        var lesson = Lesson(
            "CS2100",
            Option("T01", WeekDay.Monday, 480, 540),
            Option("T02", WeekDay.Monday, 1080, 1140),
            Option("T03", WeekDay.Monday, 840, 900)
        );

        ClassOf(Solve([Person(A, preferences, lesson)]).Single(), A, "CS2100").ShouldBe("T03");
    }

    [Fact]
    public void Solve_FewerCampusDays_UsesOneDay() =>
        ClassOf(
                Solve([
                        Person(
                            A,
                            new PreferencePayload { FewerCampusDays = true },
                            Lesson("CS2100", Monday10),
                            Lesson(
                                "CS2101",
                                Option("V01", WeekDay.Tuesday, 700, 760),
                                Option("V02", WeekDay.Monday, 700, 760)
                            )
                        ),
                    ])
                    .Single(),
                A,
                "CS2101"
            )
            .ShouldBe("V02");

    [Fact]
    public void Solve_LunchBreak_KeepsAnHourFree() =>
        ClassOf(
                Solve([
                        Person(
                            A,
                            new PreferencePayload { LunchBreak = true },
                            Lesson("CS2100", Option("T01", WeekDay.Monday, 660, 780)),
                            Lesson(
                                "CS2101",
                                Option("V01", WeekDay.Monday, 780, 840),
                                Option("V02", WeekDay.Monday, 900, 960)
                            )
                        ),
                    ])
                    .Single(),
                A,
                "CS2101"
            )
            .ShouldBe("V02");

    [Fact]
    public void Solve_MaxConsecutiveHours_AddsABreak() =>
        ClassOf(
                Solve([
                        Person(
                            A,
                            new PreferencePayload { MaxConsecutiveHours = 2 },
                            Lesson("CS2100", Option("T01", WeekDay.Monday, 840, 960)),
                            Lesson(
                                "CS2101",
                                Option("V01", WeekDay.Monday, 960, 1020),
                                Option("V02", WeekDay.Monday, 1020, 1080)
                            )
                        ),
                    ])
                    .Single(),
                A,
                "CS2101"
            )
            .ShouldBe("V02");

    [Fact]
    public void Solve_CompactDays_ClosesGapsEvenLateAtNight() =>
        ClassOf(
                Solve([
                        Person(
                            A,
                            new PreferencePayload { CompactDays = true },
                            Lesson("CS2100", Option("T01", WeekDay.Monday, 1200, 1320)),
                            Lesson(
                                "CS2101",
                                Option("V01", WeekDay.Monday, 600, 660),
                                Option("V02", WeekDay.Monday, 1140, 1200)
                            )
                        ),
                    ])
                    .Single(),
                A,
                "CS2101"
            )
            .ShouldBe("V02");

    [Fact]
    public void Solve_NothingToGain_LeavesTheTimetableAlone() =>
        ClassOf(Solve([Person(A, None, Lesson("CS2100", Tuesday10, Monday10))]).Single(), A, "CS2100")
            .ShouldBe("T02");

    [Fact]
    public void Solve_Focus_DecidesBetweenAPreferenceAndASharedClass()
    {
        // Three half hours too early, against one class shared in six weeks
        var early = Option("T01", WeekDay.Monday, 480, 540, EvenWeeks);
        var late = Option("T02", WeekDay.Monday, 840, 900, EvenWeeks);
        var friend = new ParticipantInput(B, Guid.NewGuid(), false, None, [Lesson("CS2100", early)]);
        var me = Person(A, new PreferencePayload { EarliestStart = 720 }, Lesson("CS2100", late, early));

        ClassOf(Solve([me, friend]).Single(), A, "CS2100").ShouldBe("T02");
        ClassOf(Solve([me, friend], focus: SolveFocus.Together).Single(), A, "CS2100").ShouldBe("T01");
    }

    [Fact]
    public void Solve_SeveralAnswers_AreDistinctAndBestFirst()
    {
        var options = Enumerable
            .Range(1, 6)
            .Select(i => Option($"T{i:00}", WeekDay.Monday, 480 + i * 60, 540 + i * 60))
            .ToArray();

        var solutions = Solve(
            [Person(A, None, Lesson("CS2100", options)), Person(B, None, Lesson("CS2100", options))],
            max: 3
        );

        solutions.Count.ShouldBe(3);
        solutions.Select(s => ClassOf(s, A, "CS2100")).ShouldBeUnique();
        solutions.ShouldAllBe(s => ClassOf(s, A, "CS2100") == ClassOf(s, B, "CS2100"));
        solutions.Select(s => s.Score).ShouldBeInOrder(SortDirection.Descending);
    }

    [Fact]
    public void Solve_NothingCanMove_GivesOneAnswer() =>
        Solve([Person(A, None, Lesson("CS2100", Monday10))], max: 3).Count.ShouldBe(1);
}
