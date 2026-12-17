using Backend.Data;
using Backend.Models;
using Microsoft.EntityFrameworkCore;

namespace Backend.Services.Optimiser;

public class OptimiserPreferenceService(AppDbContext context)
{
    /// <summary>Used for people who haven't said what they prefer.</summary>
    public static readonly PreferencePayload Defaults = new() { EarliestStart = 9 * 60, LunchBreak = true };

    /// <summary>
    /// Each person's preferences for this room. Someone who set them only in another room gets their
    /// latest ones, without the pinned and recorded lessons, which belong to that timetable.
    /// </summary>
    public async Task<Dictionary<Guid, PreferencePayload>> GetAsync(
        Guid roomId,
        IReadOnlyCollection<Guid> userIds
    )
    {
        var rows = await context
            .OptimiserPreferences.AsNoTracking()
            .Where(p => userIds.Contains(p.UserId))
            .ToListAsync();

        return rows.GroupBy(p => p.UserId)
            .ToDictionary(
                g => g.Key,
                g =>
                    g.FirstOrDefault(p => p.RoomId == roomId)?.Payload
                    ?? g.MaxBy(p => p.UpdatedAt)!.Payload with { Pinned = [], Recorded = [] }
            );
    }

    public async Task SetAsync(Guid roomId, Guid userId, PreferencePayload payload)
    {
        var now = DateTime.UtcNow;
        await context.UpsertAsync(
            () =>
                context
                    .OptimiserPreferences.Where(p => p.UserId == userId && p.RoomId == roomId)
                    .ExecuteUpdateAsync(set =>
                        set.SetProperty(p => p.Payload, payload).SetProperty(p => p.UpdatedAt, now)
                    ),
            () =>
                new OptimiserPreference
                {
                    UserId = userId,
                    RoomId = roomId,
                    Payload = payload,
                    UpdatedAt = now,
                }
        );
    }
}
