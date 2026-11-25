using Backend.Data;
using Microsoft.EntityFrameworkCore;

namespace Backend.Services.Maintenance;

public class DatabaseMaintenanceService(
    IServiceScopeFactory scopeFactory,
    DatabaseBackup backup,
    TimeProvider time,
    ILogger<DatabaseMaintenanceService> logger
) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromHours(1), time);

        do
        {
            try
            {
                await RunOnceAsync();
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Database maintenance failed");
            }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    public async Task RunOnceAsync()
    {
        var now = time.GetUtcNow().UtcDateTime;
        if (backup.HasSnapshotFor("daily", DateOnly.FromDateTime(now)))
            return;

        await using var scope = scopeFactory.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var cutoff = now.AddDays(-7);
        await context
            .RefreshTokens.Where(t => t.ExpiresAt < now || t.RevokedAt < cutoff)
            .ExecuteDeleteAsync();

        var path = await backup.SnapshotAsync(context, "daily");
        logger.LogInformation("Database backed up to {Path}", path);
    }
}
