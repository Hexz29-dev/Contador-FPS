using System.Diagnostics;
using FpsCounter.Capture;

namespace FpsCounter.Tests;

public class StreamClockTests
{
    private static long Ms(double ms) => (long)(ms * Stopwatch.Frequency / 1000.0);

    [Fact]
    public void No_events_returns_zero() => Assert.Equal(0, new StreamClock().Now(Ms(10_000)));

    [Fact]
    public void Within_delivery_delay_returns_latest_event()
    {
        var c = new StreamClock();
        c.OnEvent(5000, Ms(1000));
        Assert.Equal(5000, c.Now(Ms(1500)), 3);
    }

    [Fact]
    public void Stalled_stream_advances_after_grace()
    {
        var c = new StreamClock();
        c.OnEvent(5000, Ms(1000));
        Assert.Equal(7000, c.Now(Ms(4100)), 3);
    }

    [Fact]
    public void Out_of_order_event_keeps_maximum()
    {
        var c = new StreamClock();
        c.OnEvent(5000, Ms(1000));
        c.OnEvent(4990, Ms(1010));
        Assert.Equal(5000, c.Now(Ms(1020)), 3);
    }
}
