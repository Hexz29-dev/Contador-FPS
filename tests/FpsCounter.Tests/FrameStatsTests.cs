using FpsCounter.Stats;

namespace FpsCounter.Tests;

public class FrameStatsTests
{
    private static double Feed(FrameStats s, double start, double intervalMs, int count)
    {
        double last = start;
        for (int i = 0; i < count; i++)
        {
            last = start + i * intervalMs;
            s.AddFrame(last);
        }
        return last;
    }

    [Fact]
    public void Steady_100fps_reports_100fps_10ms()
    {
        var s = new FrameStats();
        var last = Feed(s, 0, 10, 201); // 2 s
        var snap = s.GetSnapshot(last);
        Assert.True(snap.HasData);
        Assert.Equal(100, snap.Fps, 0);
        Assert.Equal(10, snap.FrameTimeMs, 2);
        Assert.Equal(100, snap.OnePercentLowFps, 1);
    }

    [Fact]
    public void OnePercentLow_is_average_of_worst_1pct_frametimes()
    {
        // 990 intervalos de 10 ms + 10 de 50 ms dentro de 10 s -> 1% low = 20 fps
        var s = new FrameStats();
        double t = 0;
        s.AddFrame(t);
        for (int i = 0; i < 1000; i++) { t += (i % 100 == 50) ? 50 : 10; s.AddFrame(t); }
        Assert.Equal(20, s.GetSnapshot(t).OnePercentLowFps, 1);
    }

    [Fact]
    public void Stale_frames_report_no_data_after_1s()
    {
        var s = new FrameStats();
        var last = Feed(s, 0, 16.667, 120);
        var snap = s.GetSnapshot(last + 1001);
        Assert.False(snap.HasData);
        Assert.Equal(0, snap.Fps);
    }

    [Fact]
    public void Very_high_fps_for_12s_stays_correct()
    {
        var s = new FrameStats();
        var last = Feed(s, 0, 0.5, 24001); // 2000 fps
        var snap = s.GetSnapshot(last);
        Assert.Equal(2000, snap.Fps, 0);
        Assert.Equal(2000, snap.OnePercentLowFps, 0);
    }

    [Fact]
    public void History_holds_last_120_frametimes_oldest_first()
    {
        var s = new FrameStats();
        double t = 0;
        s.AddFrame(t);
        for (int i = 1; i <= 200; i++) { t += i; s.AddFrame(t); }
        var h = s.GetSnapshot(t).History;
        Assert.Equal(120, h.Length);
        Assert.Equal(81f, h[0]);
        Assert.Equal(200f, h[^1]);
    }

    [Fact]
    public void Single_frame_has_no_frametime()
    {
        var s = new FrameStats();
        s.AddFrame(5);
        var snap = s.GetSnapshot(5);
        Assert.Equal(1, snap.Fps);
        Assert.Equal(0, snap.FrameTimeMs);
    }

    [Fact]
    public void Ring_buffer_wraparound_and_empty_case()
    {
        var s = new FrameStats(8);
        var empty = s.GetSnapshot(0);
        Assert.False(empty.HasData);
        Assert.Equal(double.NegativeInfinity, s.LastFrameMs);

        Feed(s, 0, 10, 20); // 0..190, only the last 8 retained
        Assert.Equal(190, s.LastFrameMs);
        var snap = s.GetSnapshot(190);
        Assert.Equal(8, snap.Fps);
        Assert.Equal(7, snap.History.Length);
        Assert.All(snap.History, v => Assert.Equal(10f, v));
    }
}
