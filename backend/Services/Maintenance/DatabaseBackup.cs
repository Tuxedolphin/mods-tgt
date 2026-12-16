using Backend.Data;
using Backend.Settings;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Backend.Services.Maintenance;

/// <summary>
/// Writes consistent snapshots of the live database with <c>VACUUM INTO</c> and keeps the newest
/// <see cref="Keep"/> per label.
/// </summary>
public class DatabaseBackup(IOptions<AppSettings> settings, TimeProvider time)
{
    public const int Keep = 14;

    private readonly AppSettings _settings = settings.Value;

    public async Task<string> SnapshotAsync(AppDbContext context, string label)
    {
        Directory.CreateDirectory(_settings.BackupDirectory);

        var path = Path.Combine(
            _settings.BackupDirectory,
            $"mod-together-{label}-{time.GetUtcNow():yyyyMMdd-HHmmss}.db"
        );
        await context.Database.ExecuteSqlRawAsync("VACUUM INTO {0}", path);

        foreach (var old in List(label).Skip(Keep))
            File.Delete(old);

        return path;
    }

    public bool HasSnapshotFor(string label, DateOnly date) =>
        List(label).Any(f => Path.GetFileName(f).Contains($"-{label}-{date:yyyyMMdd}-"));

    private IEnumerable<string> List(string label) =>
        Directory.Exists(_settings.BackupDirectory)
            ? Directory
                .GetFiles(_settings.BackupDirectory, $"mod-together-{label}-*.db")
                .OrderByDescending(f => f, StringComparer.Ordinal)
            : [];
}
