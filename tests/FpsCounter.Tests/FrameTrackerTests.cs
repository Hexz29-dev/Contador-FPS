using FpsCounter.Stats;

namespace FpsCounter.Tests;

public class FrameTrackerTests
{
    [Fact]
    public void Kernel_only_process_is_counted()
    {
        var t = new FrameTracker();
        for (int i = 0; i <= 60; i++) t.OnPresent(42, PresentSource.DxgKrnl, i * 16.667);
        Assert.Equal(60, t.GetSnapshot(42, 1000)!.Value.Fps, 0);
    }

    [Fact]
    public void Kernel_events_ignored_once_process_uses_dxgi()
    {
        var t = new FrameTracker();
        for (int i = 0; i <= 60; i++)
        {
            t.OnPresent(7, PresentSource.Dxgi, i * 16.667);
            t.OnPresent(7, PresentSource.DxgKrnl, i * 16.667 + 0.1);
        }
        Assert.Equal(60, t.GetSnapshot(7, 1000)!.Value.Fps, 0);
    }

    [Fact]
    public void Unknown_pid_returns_null() => Assert.Null(new FrameTracker().GetSnapshot(1, 0));

    [Fact]
    public void Prune_drops_idle_pids_after_5s()
    {
        var t = new FrameTracker();
        t.OnPresent(9, PresentSource.Dxgi, 0);
        t.Prune(5001);
        Assert.Null(t.GetSnapshot(9, 5001));
    }

    [Fact]
    public void Out_of_order_timestamp_is_ignored()
    {
        var t = new FrameTracker();
        t.OnPresent(5, PresentSource.Dxgi, 0);
        t.OnPresent(5, PresentSource.Dxgi, 10);
        t.OnPresent(5, PresentSource.Dxgi, 20);
        t.OnPresent(5, PresentSource.Dxgi, 15);
        Assert.Equal(3, t.GetSnapshot(5, 20)!.Value.Fps, 0);
    }

    [Fact]
    public void CopyActivePids_lists_tracked_pids_up_to_capacity()
    {
        var t = new FrameTracker();
        t.OnPresent(1, PresentSource.Dxgi, 0);
        t.OnPresent(2, PresentSource.Dxgi, 0);
        t.OnPresent(3, PresentSource.Dxgi, 0);
        Span<int> all = stackalloc int[8];
        var n = t.CopyActivePids(all);
        Assert.Equal(3, n);
        var got = all[..n].ToArray();
        Array.Sort(got);
        Assert.Equal(new[] { 1, 2, 3 }, got);
        Span<int> two = stackalloc int[2];
        Assert.Equal(2, t.CopyActivePids(two));
    }
}
