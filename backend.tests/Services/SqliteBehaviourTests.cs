using Backend.Data;
using Backend.Models;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace Backend.Tests.Services;

[Collection(nameof(ServiceTestCollection))]
public class SqliteBehaviourTests(DatabaseFixture db) : IAsyncLifetime
{
    public async Task InitializeAsync() => await db.ResetAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task DateTimes_ReadBack_HaveUtcKind()
    {
        await using var context = db.CreateContext();
        var stamp = new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc);
        var userId = await context.SeedProfileAsync(avatarUpdatedAt: stamp);
        await context.SeedTimetableAsync(userId);

        await using var read = db.CreateContext();
        var profile = await read.Profiles.SingleAsync(p => p.Id == userId);
        var timetable = await read.Timetables.SingleAsync(t => t.UserId == userId);

        profile.AvatarUpdatedAt.ShouldBe(stamp);
        profile.AvatarUpdatedAt!.Value.Kind.ShouldBe(DateTimeKind.Utc);
        timetable.CreatedAt.Kind.ShouldBe(DateTimeKind.Utc);
    }

    [Fact]
    public async Task HandlePrefixSearch_IsCaseInsensitive()
    {
        await using var context = db.CreateContext();
        await context.SeedProfileAsync(handle: "alice-smith");

        var matches = await context
            .Profiles.Where(p => EF.Functions.Like(p.Handle!, "ALI%"))
            .CountAsync();

        matches.ShouldBe(1);
    }

    [Fact]
    public async Task DeletingRoom_CascadesToMembers()
    {
        await using var context = db.CreateContext();
        var userId = await context.SeedProfileAsync();
        var roomId = await context.SeedRoomAsync();
        context.RoomMembers.Add(
            new RoomMember
            {
                RoomId = roomId,
                UserId = userId,
                Role = Backend.DTOs.RoomRole.Editor,
            }
        );
        await context.SaveChangesAsync();

        await context.Rooms.Where(r => r.Id == roomId).ExecuteDeleteAsync();

        (await context.RoomMembers.CountAsync()).ShouldBe(0);
    }

    [Fact]
    public async Task FileDatabase_UsesWalJournal()
    {
        var path = Path.Combine(Path.GetTempPath(), $"wal-{Guid.NewGuid():N}.db");
        try
        {
            await using (
                var context = new AppDbContext(
                    new DbContextOptionsBuilder<AppDbContext>()
                        .UseSqlite($"Data Source={path};Pooling=False")
                        .Options
                )
            )
            {
                await context.Database.MigrateAsync();
                var mode = await context
                    .Database.SqlQueryRaw<string>("PRAGMA journal_mode")
                    .ToListAsync();
                mode.Single().ShouldBe("wal");
            }
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            foreach (var file in Directory.GetFiles(Path.GetTempPath(), Path.GetFileName(path) + "*"))
                File.Delete(file);
        }
    }
}
