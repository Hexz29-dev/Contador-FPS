using FpsCounter;

namespace FpsCounter.Tests;

public class PresentingPidTests
{
    private static int Parent(int pid) => pid switch { 101 => 100, 102 => 100, 201 => 200, _ => 0 };

    [Fact]
    public void Foreground_with_data_is_itself()
    {
        var active = new (int, double)[] { (100, 60), (101, 144) };
        Assert.Equal(100, ForegroundWatcher.ResolvePresentingPid(100, active, Parent));
    }

    [Fact]
    public void Single_active_child_is_chosen()
    {
        var active = new (int, double)[] { (101, 60), (201, 30) };
        Assert.Equal(101, ForegroundWatcher.ResolvePresentingPid(100, active, Parent));
    }

    [Fact]
    public void Highest_fps_child_wins()
    {
        var active = new (int, double)[] { (101, 30), (102, 75), (201, 200) };
        Assert.Equal(102, ForegroundWatcher.ResolvePresentingPid(100, active, Parent));
    }

    [Fact]
    public void No_child_falls_back_to_foreground()
    {
        var active = new (int, double)[] { (201, 60) };
        Assert.Equal(100, ForegroundWatcher.ResolvePresentingPid(100, active, Parent));
    }

    [Fact]
    public void Invalid_foreground_pid_never_matches_unknown_parents()
    {
        var active = new (int, double)[] { (101, 60) };
        Assert.Equal(0, ForegroundWatcher.ResolvePresentingPid(0, active, _ => 0));
    }

    [Fact]
    public void ChooseSnapshot_uses_active_child_when_foreground_has_no_frames()
    {
        var t = new FpsCounter.Stats.FrameTracker();
        for (int i = 0; i <= 60; i++) t.OnPresent(101, FpsCounter.Stats.PresentSource.Dxgi, i * 16.667);
        var (snap, pid) = ForegroundWatcher.ChooseSnapshot(100, 1, t, 1000, Parent);
        Assert.Equal(101, pid);
        Assert.True(snap is { HasData: true });
    }

    [Fact]
    public void ChooseSnapshot_own_process_or_no_child_yields_nothing()
    {
        var t = new FpsCounter.Stats.FrameTracker();
        Assert.Null(ForegroundWatcher.ChooseSnapshot(1, 1, t, 0, Parent).Snap);
        Assert.Null(ForegroundWatcher.ChooseSnapshot(100, 1, t, 0, Parent).Snap);
    }
}
