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
    [Fact]
    public void Ring_starts_small_and_grows_by_doubling_up_to_max()
    {
        var s = new FrameStats();
        Assert.Equal(FrameStats.DefaultInitialCapacity, s.Capacity);

        var last = Feed(s, 0, 0.5, 24001); // 2000 fps por 12 s: precisa de mais de 20000 posições
        Assert.Equal(FrameStats.DefaultMaxCapacity, s.Capacity);
        var snap = s.GetSnapshot(last);
        Assert.Equal(2000, snap.Fps, 0);
        Assert.Equal(2000, snap.OnePercentLowFps, 0);
    }

    [Fact]
    public void Growth_preserves_order_and_values()
    {
        var s = new FrameStats(capacity: 64, initialCapacity: 2);
        double t = 0;
        s.AddFrame(t);
        for (int i = 1; i <= 40; i++) { t += i; s.AddFrame(t); } // intervalos 1..40
        Assert.Equal(64, s.Capacity);
        var h = s.GetSnapshot(t).History;
        Assert.Equal(40, h.Length);
        for (int i = 0; i < 40; i++) Assert.Equal(i + 1, h[i]);
    }

    [Fact]
    public void Growth_stops_at_max_and_ring_wraps()
    {
        var s = new FrameStats(capacity: 10, initialCapacity: 4);
        Feed(s, 0, 10, 25); // 0..240
        Assert.Equal(10, s.Capacity);
        var snap = s.GetSnapshot(240);
        Assert.Equal(10, snap.Fps);
        Assert.Equal(9, snap.History.Length);
        Assert.All(snap.History, v => Assert.Equal(10f, v));
    }

    [Fact]
    public void Clear_empties_but_keeps_working()
    {
        var s = new FrameStats();
        Feed(s, 0, 10, 300);
        s.Clear();
        Assert.Equal(double.NegativeInfinity, s.LastFrameMs);
        Assert.False(s.GetSnapshot(3000).HasData);
        var last = Feed(s, 5000, 10, 101);
        Assert.Equal(100, s.GetSnapshot(last).Fps, 0);
    }

    [Fact]
    public void FramesInLastSecond_matches_snapshot_fps()
    {
        var s = new FrameStats();
        var last = Feed(s, 0, 4, 1000); // 250 fps
        Assert.Equal((int)s.GetSnapshot(last).Fps, s.FramesInLastSecond(last));
        Assert.Equal(0, s.FramesInLastSecond(last + 1001));
    }

    [Fact]
    public void Snapshot_with_external_scratch_rejects_small_buffer()
    {
        var s = new FrameStats();
        var last = Feed(s, 0, 10, 50);
        var scratch = new double[FrameStats.DefaultMaxCapacity];
        Assert.Equal(s.GetSnapshot(last), s.GetSnapshot(last, scratch), SnapshotComparer.Instance);
        Assert.Throws<ArgumentException>(() => s.GetSnapshot(last, new double[10]));
    }

    private sealed class SnapshotComparer : IEqualityComparer<StatsSnapshot>
    {
        public static readonly SnapshotComparer Instance = new();
        public bool Equals(StatsSnapshot a, StatsSnapshot b)
            => a.Fps == b.Fps && a.FrameTimeMs == b.FrameTimeMs && a.OnePercentLowFps == b.OnePercentLowFps
               && a.HasData == b.HasData && a.History.SequenceEqual(b.History);
        public int GetHashCode(StatsSnapshot s) => s.Fps.GetHashCode();
    }
}
