using Backend.Data;
using Backend.Services.Maintenance;
using Backend.Settings;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using Shouldly;

namespace Backend.Tests.Services;

public class DatabaseBackupTests : IAsyncLifetime
{
    private readonly string _directory = Path.Combine(
        Path.GetTempPath(),
        $"mod-together-backup-{Guid.NewGuid():N}"
    );
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 11, 25, 3, 0, 0, TimeSpan.Zero));
    private AppSettings _settings = null!;

    private AppDbContext CreateContext(string path) =>
        new(new DbContextOptionsBuilder<AppDbContext>().UseSqlite($"Data Source={path}").Options);

    public async Task InitializeAsync()
    {
        _settings = new AppSettings { DataDirectory = _directory };
        Directory.CreateDirectory(_directory);
        await using var context = CreateContext(_settings.DatabasePath);
        await context.Database.MigrateAsync();
        await context.SeedProfileAsync(handle: "kept-in-backup");
    }

    public Task DisposeAsync()
    {
        SqliteConnection.ClearAllPools();
        Directory.Delete(_directory, recursive: true);
        return Task.CompletedTask;
    }

    [Fact]
    public async Task Snapshot_IsAReadableCopy()
    {
        var backup = new DatabaseBackup(Options.Create(_settings), _time);
        await using var context = CreateContext(_settings.DatabasePath);

        var path = await backup.SnapshotAsync(context, "daily");

        await using var copy = CreateContext(path);
        (await copy.Profiles.SingleAsync()).Handle.ShouldBe("kept-in-backup");
        backup.HasSnapshotFor("daily", new DateOnly(2026, 11, 25)).ShouldBeTrue();
        backup.HasSnapshotFor("daily", new DateOnly(2026, 11, 26)).ShouldBeFalse();
    }

    [Fact]
    public async Task Snapshot_TwiceInOneDay_DoesNotCollide()
    {
        var backup = new DatabaseBackup(Options.Create(_settings), _time);
        await using var context = CreateContext(_settings.DatabasePath);

        await backup.SnapshotAsync(context, "pre-migrate");
        _time.Advance(TimeSpan.FromMinutes(5));
        await backup.SnapshotAsync(context, "pre-migrate");

        Directory.GetFiles(_settings.BackupDirectory).Length.ShouldBe(2);
    }

    [Fact]
    public async Task Snapshot_KeepsOnlyNewestPerLabel()
    {
        var backup = new DatabaseBackup(Options.Create(_settings), _time);
        await using var context = CreateContext(_settings.DatabasePath);
        await backup.SnapshotAsync(context, "pre-migrate");

        for (var day = 0; day < DatabaseBackup.Keep + 3; day++)
        {
            await backup.SnapshotAsync(context, "daily");
            _time.Advance(TimeSpan.FromDays(1));
        }

        Directory.GetFiles(_settings.BackupDirectory, "*-daily-*").Length.ShouldBe(DatabaseBackup.Keep);
        Directory.GetFiles(_settings.BackupDirectory, "*-pre-migrate-*").Length.ShouldBe(1);
        backup.HasSnapshotFor("daily", new DateOnly(2026, 11, 25)).ShouldBeFalse();
    }
}
