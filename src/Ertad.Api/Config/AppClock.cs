namespace Ertad.Config;

/// <summary>The time of the app: real time, plus the offset of the demo clock (0 without demo). Everything that is about groups,
/// orders and people uses it. Cookies, rate limits and timers use real time.</summary>
public sealed class AppClock(TimeProvider real) : TimeProvider
{
    private long _offsetSeconds;
    /// <summary>Ticks of a pinned time, 0 when not pinned.</summary>
    private long _pinnedTicks;

    public TimeSpan Offset
    {
        get => TimeSpan.FromSeconds(Interlocked.Read(ref _offsetSeconds));
        set => Interlocked.Exchange(ref _offsetSeconds, (long)value.TotalSeconds);
    }

    public DateTimeOffset RealNow => real.GetUtcNow();

    /// <summary>In milliseconds, so that a stored time is equal to the one in memory.</summary>
    public override DateTimeOffset GetUtcNow()
    {
        var pinned = Interlocked.Read(ref _pinnedTicks);
        var now = pinned != 0 ? new DateTimeOffset(pinned, TimeSpan.Zero) : RealNow + Offset;
        return new DateTimeOffset(now.UtcTicks / TimeSpan.TicksPerMillisecond * TimeSpan.TicksPerMillisecond, TimeSpan.Zero);
    }

    /// <summary>Stops the clock at this time; when it is stopped already, only forward. While the demo clock jumps from event to event (and while
    /// the demo is seeded) real time must not move it on, or events a few milliseconds apart are passed over (TECHNICAL.md 18).</summary>
    public void Pin(DateTimeOffset at)
    {
        var pinned = Interlocked.Read(ref _pinnedTicks);
        Interlocked.Exchange(ref _pinnedTicks, pinned != 0 && pinned > at.UtcTicks ? pinned : at.UtcTicks);
    }

    /// <summary>Lets the clock run again from the pinned time on, with the offset rounded up to a second, which it returns.</summary>
    public long Unpin()
    {
        var pinned = Interlocked.Read(ref _pinnedTicks);
        if (pinned != 0)
            Offset = TimeSpan.FromSeconds(Math.Ceiling((new DateTimeOffset(pinned, TimeSpan.Zero) - RealNow).TotalSeconds));
        Interlocked.Exchange(ref _pinnedTicks, 0);
        return (long)Offset.TotalSeconds;
    }
}
