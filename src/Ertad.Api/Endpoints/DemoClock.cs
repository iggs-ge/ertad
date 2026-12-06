using System.Text.Json;
using Ertad.Config;
using Ertad.Contract;
using Ertad.Data;
using Ertad.Domain;
using Ertad.Flow;
using Ertad.Worker;
using Microsoft.EntityFrameworkCore;

namespace Ertad.Endpoints;

/// <summary>Moves the time of the demo on (D-2). Not one writer run: the worker takes the lock for each step, at the time of each event on the way.</summary>
public static class DemoClock
{
    public static async Task<IResult> MoveAsync(Call call, ClockInput input, AppDb db, AppClock clock, Ticker ticker, Writer writer, CancellationToken stop)
    {
        if (!await db.Settings.AnyAsync(s => s.IsDemo, stop))
            throw DomainException.NotFound();
        await ticker.Gate.WaitAsync(stop);
        try
        {
            if (await writer.FindAsync(db, call.UserScope, call.Key) is { } stored)
                return Results.Text(stored.Body, "application/json");

            var first = await JumpAsync(clock, ticker, writer, input.To);
            var now = clock.GetUtcNow();
            var answer = new ClockAnswer(now, $"It is {Texts.Time(now)} now.{(first is null ? "" : $" {first.Text}.")}");
            var body = JsonSerializer.Serialize(answer, JsonDefaults.Api);
            await writer.RunAsync(call.Actor, work => writer.KeepAsync(work, call.UserScope, call.Key, new StoredAnswer(StatusCodes.Status200OK, body)));
            return Results.Text(body, "application/json");
        }
        finally
        {
            ticker.Gate.Release();
        }
    }

    /// <summary>The jump, with the gate taken. The clock stands still during it and first does what fell due in real time since the last run:
    /// an event that is already past is never the next event, and must not wait for a later one (a planned accept would come after its deadline).</summary>
    /// <returns>The event jumped to, for <see cref="ClockStep.NextEvent"/>.</returns>
    public static async Task<NextEvent?> JumpAsync(AppClock clock, Ticker ticker, Writer writer, ClockStep to)
    {
        clock.Pin(clock.GetUtcNow());
        try
        {
            await ticker.RunAsync(CancellationToken.None); // a jump that began is finished, also when the browser goes away
            var first = to == ClockStep.NextEvent ? await ticker.NextEventAsync(clock.GetUtcNow()) : null;
            var target = first?.At ?? clock.GetUtcNow().AddHours(to == ClockStep.Hour ? 1 : 24);
            while (await ticker.NextEventAsync(clock.GetUtcNow()) is { } next && next.At <= target)
                await MoveTo(writer, clock, ticker, next.At);
            await MoveTo(writer, clock, ticker, target);
            return first;
        }
        finally
        {
            var offset = clock.Unpin();
            await writer.RunAsync(Actor.Time, work =>
            {
                work.Settings.ClockOffsetSeconds = offset;
                return Task.CompletedTask;
            });
        }
    }

    /// <summary>Only forward, to the event exactly; the offset is stored at each step, so that a stopped app goes on from there.</summary>
    private static async Task MoveTo(Writer writer, AppClock clock, Ticker ticker, DateTimeOffset time)
    {
        clock.Pin(time);
        var offset = (long)Math.Ceiling((clock.GetUtcNow() - clock.RealNow).TotalSeconds);
        await writer.RunAsync(Actor.Time, work =>
        {
            if (offset > work.Settings.ClockOffsetSeconds)
                work.Settings.ClockOffsetSeconds = offset;
            return Task.CompletedTask;
        });
        await ticker.RunAsync(CancellationToken.None);
    }
}
