using System.ComponentModel.DataAnnotations;
using Backend.Data;
using Backend.Models;
using Backend.Services.Optimiser;
using Shouldly;

namespace Backend.Tests.Services;

[Collection(nameof(ServiceTestCollection))]
public class OptimiserPreferenceServiceTests(DatabaseFixture db) : IAsyncLifetime
{
    private readonly AppDbContext _context = db.CreateContext();
    private OptimiserPreferenceService Service => new(_context);

    public async Task InitializeAsync() => await db.ResetAsync();

    public async Task DisposeAsync() => await _context.DisposeAsync();

    private static readonly LessonKey Lecture = new() { ModuleCode = "CS2100", LessonType = "Lecture" };

    [Fact]
    public async Task SetAsync_Twice_KeepsTheLatest()
    {
        var user = await _context.SeedProfileAsync();
        var room = await _context.SeedRoomAsync();

        await Service.SetAsync(room, user, new PreferencePayload { EarliestStart = 600 });
        await Service.SetAsync(room, user, new PreferencePayload { DaysOff = [WeekDay.Friday] });
        _context.ChangeTracker.Clear();

        var saved = (await Service.GetAsync(room, [user]))[user];
        saved.EarliestStart.ShouldBeNull();
        saved.DaysOff.ShouldBe([WeekDay.Friday]);
    }

    [Fact]
    public async Task GetAsync_OtherRoomsPreferences_CarryOverWithoutTheirLessons()
    {
        var user = await _context.SeedProfileAsync();
        await Service.SetAsync(
            await _context.SeedRoomAsync(),
            user,
            new PreferencePayload { EarliestStart = 600, Pinned = [Lecture], Recorded = [Lecture] }
        );

        var carried = (await Service.GetAsync(await _context.SeedRoomAsync(), [user]))[user];

        carried.EarliestStart.ShouldBe(600);
        carried.Pinned.ShouldBeEmpty();
        carried.Recorded.ShouldBeEmpty();
    }

    [Fact]
    public async Task GetAsync_NeverSet_IsMissing() =>
        (await Service.GetAsync(Guid.NewGuid(), [Guid.NewGuid()])).ShouldBeEmpty();

    [Fact]
    public void Payload_StartAfterEnd_IsInvalid()
    {
        var payload = new PreferencePayload { EarliestStart = 1000, LatestEnd = 900 };
        Validator.TryValidateObject(payload, new ValidationContext(payload), null, true).ShouldBeFalse();
    }
}
