using Backend.Exceptions;

namespace Backend.Services.Optimiser;

/// <summary>Lets one solve run at a time, as each keeps several cores busy on a server shared with other apps.</summary>
public class OptimiserGate
{
    private static readonly TimeSpan MaxWait = TimeSpan.FromSeconds(20);
    private readonly SemaphoreSlim _slot = new(1, 1);

    public async Task<T> RunAsync<T>(Func<T> solve, CancellationToken ct)
    {
        if (!await _slot.WaitAsync(MaxWait, ct))
            throw new ConflictException("Lots of people are looking for a better fit. Try again in a minute.");
        try
        {
            return await Task.Run(solve, CancellationToken.None);
        }
        finally
        {
            _slot.Release();
        }
    }
}
