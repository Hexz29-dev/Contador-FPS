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
}
