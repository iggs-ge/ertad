using Ertad.Config;

namespace Ertad.Worker;

/// <summary>Runs the steps at the start, at each event, and at least every minute (Y-1).</summary>
public sealed class WorkerService(Ticker ticker, AppClock clock, ILogger<WorkerService> log) : BackgroundService
{
    private static readonly TimeSpan Longest = TimeSpan.FromMinutes(1);

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            var wait = Longest;
            try
            {
                await ticker.Gate.WaitAsync(ct);
                try
                {
                    await ticker.RunAsync(ct);
                }
                finally
                {
                    ticker.Gate.Release();
                }
                if (await ticker.NextEventAsync(clock.GetUtcNow()) is { } next && next.At - clock.GetUtcNow() < Longest)
                    wait = next.At - clock.GetUtcNow();
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                log.LogError(e, "A run of the worker failed. It is tried again in a minute.");
            }
            await Task.Delay(wait > TimeSpan.Zero ? wait : TimeSpan.FromMilliseconds(10), ct);
        }
    }
}
