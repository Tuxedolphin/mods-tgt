using Backend.DTOs;
using Backend.DTOs.Mappings;
using Backend.Models;
using Backend.Services.Rooms;
using Shouldly;

namespace Backend.Tests.Unit;

public class TimetableMappingsTests
{
    // === Helpers ===

    private static TimetableModule MakeModule() =>
        new()
        {
            ModuleCode = "CS2040S",
            LessonNo = "1",
            LessonType = "Lecture",
            Colour = "#ffffff",
        };

    private static Timetable MakeTimetable() =>
        new()
        {
            Id = Guid.NewGuid(),
            UserId = Guid.NewGuid(),
            Name = "Test Timetable",
            Semester = 1,
            AcademicYear = "2024/2025",
            CreatedAt = DateTime.UtcNow,
            MetaData = [MakeModule(), MakeModule()],
            RoomId = Guid.NewGuid(),
        };

    private static RoomTimetable MakeRoomTimetable() =>
        new()
        {
            Id = Guid.NewGuid(),
            UserId = Guid.NewGuid(),
            Name = "Test Timetable",
            Semester = 1,
            AcademicYear = "2024/2025",
            CreatedAt = DateTime.UtcNow,
            MetaData = [MakeModule(), MakeModule()],
            RoomId = Guid.NewGuid(),
        };

    private static ProfileResponse MakeProfileResponse() =>
        new(
            Guid.NewGuid(),
            "testuser",
            "testhandle",
            "#3B82F6",
            "dark",
            "https://avatars.test/avatar.webp"
        );

    private static UpdateTimetableRequest MakeUpdateRequest() =>
        new() { Name = "Updated Timetable", MetaData = [MakeModule(), MakeModule()] };

    // === ToResponse ===

    [Fact]
    public void ToResponse_MapsAllFieldsCorrectly()
    {
        var timetable = MakeTimetable();

        var result = timetable.ToResponse();

        result.Id.ShouldBe(timetable.Id);
        result.Name.ShouldBe(timetable.Name);
        result.Semester.ShouldBe(timetable.Semester);
        result.AcademicYear.ShouldBe(timetable.AcademicYear);
        result.CreatedAt.ShouldBe(timetable.CreatedAt);
        result.MetaData.ShouldBe(timetable.MetaData);
    }

    [Fact]
    public void ToResponse_MetaData_IsNewCollection_NotSameReference()
    {
        var timetable = MakeTimetable();

        var result = timetable.ToResponse();

        result.MetaData.ShouldNotBeSameAs(timetable.MetaData);
    }

    [Fact]
    public void ToResponse_MetaData_ContentsMatchSource()
    {
        var timetable = MakeTimetable();

        var result = timetable.ToResponse();

        result.MetaData.ShouldBe(timetable.MetaData);
    }

    // === ToSummaryResponse ===

    [Fact]
    public void ToSummaryResponse_MapsAllFieldsCorrectly()
    {
        var timetable = MakeTimetable();

        var result = timetable.ToSummaryResponse();

        result.Id.ShouldBe(timetable.Id);
        result.Name.ShouldBe(timetable.Name);
        result.Semester.ShouldBe(timetable.Semester);
        result.AcademicYear.ShouldBe(timetable.AcademicYear);
        result.CreatedAt.ShouldBe(timetable.CreatedAt);
    }

    // === ToDetailedResponse ===

    [Fact]
    public void ToDetailedResponse_MapsAllFieldsCorrectly()
    {
        var timetable = MakeRoomTimetable();
        var profile = MakeProfileResponse();

        var result = timetable.ToDetailedResponse(profile);

        result.Id.ShouldBe(timetable.Id);
        result.Name.ShouldBe(timetable.Name);
        result.Profile.UserId.ShouldBe(profile.UserId);
        result.Profile.Username.ShouldBe(profile.Username);
        result.Profile.AvatarUrl.ShouldBe(profile.AvatarUrl);
        result.Semester.ShouldBe(timetable.Semester);
        result.AcademicYear.ShouldBe(timetable.AcademicYear);
        result.CreatedAt.ShouldBe(timetable.CreatedAt);
        result.MetaData.ShouldBe(timetable.MetaData);
    }

    [Fact]
    public void ToDetailedResponse_ProfileMapsCorrectly()
    {
        var timetable = MakeRoomTimetable();
        var profile = MakeProfileResponse();

        var result = timetable.ToDetailedResponse(profile);

        result.Profile.UserId.ShouldBe(profile.UserId);
        result.Profile.Username.ShouldBe(profile.Username);
    }

    // === ApplyUpdate ===

    // === ApplyUpdate ===

    [Fact]
    public void ApplyUpdate_ReturnsUpdatedCopyAndLeavesOriginalAlone()
    {
        var timetable = MakeRoomTimetable();
        var originalName = timetable.Name;
        var originalMetaData = timetable.MetaData;
        var request = MakeUpdateRequest();

        var result = timetable.ApplyUpdate(request);

        result.ShouldNotBeSameAs(timetable);
        result.Name.ShouldBe(request.Name);
        result.MetaData.ShouldBe(request.MetaData);
        timetable.Name.ShouldBe(originalName);
        timetable.MetaData.ShouldBeSameAs(originalMetaData);
    }

    [Fact]
    public void ApplyUpdate_CopiesMetaDataSoLaterRequestChangesDoNotLeak()
    {
        var requestMetaData = new List<TimetableModule> { MakeModule() };
        var request = new UpdateTimetableRequest { Name = "Name", MetaData = requestMetaData };

        var result = MakeRoomTimetable().ApplyUpdate(request);
        requestMetaData.Clear();

        result.MetaData.Count.ShouldBe(1);
    }

    [Fact]
    public void ApplyUpdate_KeepsUnrelatedFields()
    {
        var timetable = MakeRoomTimetable();

        var result = timetable.ApplyUpdate(MakeUpdateRequest());

        result.Id.ShouldBe(timetable.Id);
        result.UserId.ShouldBe(timetable.UserId);
        result.RoomId.ShouldBe(timetable.RoomId);
        result.CreatedAt.ShouldBe(timetable.CreatedAt);
        result.Semester.ShouldBe(timetable.Semester);
        result.AcademicYear.ShouldBe(timetable.AcademicYear);
    }
}
