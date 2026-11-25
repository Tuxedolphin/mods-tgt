using System.Collections.Concurrent;
using Backend.Settings;
using Microsoft.Extensions.Options;

namespace Backend.Services.Email;

public enum AuthEmailKind
{
    Confirmation,
    PasswordReset,
}

public class EmailThrottle(TimeProvider time, IOptions<AppSettings> settings)
{
    private readonly TimeProvider _time = time;
    private readonly TimeSpan _cooldown = TimeSpan.FromSeconds(settings.Value.AuthEmailCooldownSeconds);
    private readonly ConcurrentDictionary<(Guid, AuthEmailKind), DateTimeOffset> _lastSent = new();

    public bool TryAcquire(Guid userId, AuthEmailKind kind)
    {
        var now = _time.GetUtcNow();

        if (_lastSent.Count > 10_000)
        {
            foreach (var (key, sentAt) in _lastSent)
                if (now - sentAt >= _cooldown)
                    _lastSent.TryRemove(key, out _);
        }

        while (true)
        {
            if (_lastSent.TryGetValue((userId, kind), out var last))
            {
                if (now - last < _cooldown)
                    return false;
                if (_lastSent.TryUpdate((userId, kind), now, last))
                    return true;
            }
            else if (_lastSent.TryAdd((userId, kind), now))
                return true;
        }
    }
}
