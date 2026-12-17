using System.Text.Json;
using Backend.Models;
using Backend.Services.NusMods;
using Shouldly;

namespace Backend.Tests.Unit;

public class NusModsParsingTests
{
    [Theory]
    [InlineData("0800", 480)]
    [InlineData("1430", 870)]
    [InlineData("0000", 0)]
    public void ParseTimeToMinutes_ValidInput_ReturnsMinutes(string input, int expected) =>
        NusModsParsing.ParseTimeToMinutes(input).ShouldBe(expected);

    [Fact]
    public void ParseWeeks_NumericArray_ReturnsSet()
    {
        using var doc = JsonDocument.Parse("[1,2,3,7,13]");
        NusModsParsing.ParseWeeks(doc.RootElement).ShouldBe(new[] { 1, 2, 3, 7, 13 }, ignoreOrder: true);
    }

    private static IReadOnlySet<int> Weeks(string json)
    {
        using var doc = JsonDocument.Parse(json);
        return NusModsParsing.ParseWeeks(doc.RootElement);
    }

    [Theory]
    [InlineData("""{"start":"2026-08-10","end":"2026-11-13"}""", 14)]
    [InlineData("""{"start":"2026-08-10","end":"2026-11-13","weekInterval":2}""", 7)]
    [InlineData("""{"start":"2026-08-10","end":"2026-11-13","weeks":[1,4,6]}""", 3)]
    public void ParseWeeks_DateRange_CountsItsWeeks(string json, int expected) =>
        Weeks(json).Count.ShouldBe(expected);

    [Fact]
    public void WeeksOverlap_FortnightlyRanges_OnlyWhenInStep()
    {
        var first = Weeks("""{"start":"2026-08-10","end":"2026-11-13","weekInterval":2}""");
        var second = Weeks("""{"start":"2026-08-17","end":"2026-11-13","weekInterval":2}""");
        var third = Weeks("""{"start":"2026-08-24","end":"2026-11-13","weekInterval":2}""");

        NusModsParsing.WeeksOverlap(first, second).ShouldBeFalse();
        NusModsParsing.WeeksOverlap(first, third).ShouldBeTrue();
    }

    [Fact]
    public void WeeksOverlap_DatesAgainstTeachingWeeks_AreAssumedTo() =>
        NusModsParsing
            .WeeksOverlap(Weeks("[1]"), Weeks("""{"start":"2026-08-10","end":"2026-08-14"}"""))
            .ShouldBeTrue();

    [Fact]
    public void ParseModule_ValidDocument_ReturnsSessionsForRequestedSemester()
    {
        using var doc = JsonDocument.Parse("""
        {
          "moduleCode": "CS2103T",
          "semesterData": [
            { "semester": 1, "timetable": [
                { "classNo": "G12", "lessonType": "Lecture", "day": "Thursday",
                  "startTime": "0800", "endTime": "0900", "weeks": [1,2,3] } ] },
            { "semester": 2, "timetable": [] }
          ]
        }
        """);

        var result = NusModsParsing.ParseModule("CS2103T", 1, doc);

        var session = result.Sessions.ShouldHaveSingleItem();
        session.ClassNo.ShouldBe("G12");
        session.LessonType.ShouldBe("Lecture");
        session.Day.ShouldBe(WeekDay.Thursday);
        session.StartMin.ShouldBe(480);
        session.EndMin.ShouldBe(540);
        session.Weeks.ShouldBe(new[] { 1, 2, 3 }, ignoreOrder: true);
    }

    [Fact]
    public void ParseModule_SemesterMissing_ReturnsEmptySessions()
    {
        using var doc = JsonDocument.Parse("""{ "moduleCode": "CS2103T", "semesterData": [] }""");
        NusModsParsing.ParseModule("CS2103T", 1, doc).Sessions.ShouldBeEmpty();
    }
}
