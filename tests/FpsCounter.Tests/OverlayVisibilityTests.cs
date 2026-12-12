using FpsCounter.Overlay;
using FpsCounter.Stats;

namespace FpsCounter.Tests;

public class OverlayVisibilityTests
{
    private static readonly StatsSnapshot NoFrames = new(0, 0, 0, [], false);
    private static readonly StatsSnapshot Live = new(60, 16.7, 55, [16.7f], true);

    [Fact]
    public void Hides_without_game_only_when_option_is_on()
    {
        Assert.True(OverlayVisibility.ShouldHide(null, hideWhenNoGame: true, captureStopped: false));
        Assert.False(OverlayVisibility.ShouldHide(null, hideWhenNoGame: false, captureStopped: false));
    }

    [Fact]
    public void Tracked_process_without_frames_counts_as_no_game()
        => Assert.True(OverlayVisibility.ShouldHide(NoFrames, hideWhenNoGame: true, captureStopped: false));

    [Fact]
    public void Live_game_is_never_hidden()
    {
        Assert.False(OverlayVisibility.ShouldHide(Live, hideWhenNoGame: true, captureStopped: false));
        Assert.False(OverlayVisibility.ShouldHide(Live, hideWhenNoGame: false, captureStopped: false));
    }

    [Fact]
    public void Stopped_capture_stays_visible_to_show_the_problem()
        => Assert.False(OverlayVisibility.ShouldHide(null, hideWhenNoGame: true, captureStopped: true));
}
