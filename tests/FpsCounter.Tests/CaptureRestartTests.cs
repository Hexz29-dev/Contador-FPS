using System.Diagnostics;
using FpsCounter.Capture;

namespace FpsCounter.Tests;

public class CaptureRestartTests
{
    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 2)]
    [InlineData(2, 5)]
    [InlineData(3, 10)]
    [InlineData(4, 30)]
    [InlineData(5, 30)]
    [InlineData(1000, 30)]
    [InlineData(int.MaxValue, 30)]
    [InlineData(-1, 1)]
    public void Backoff_is_1_2_5_10_then_every_30s(int attempt, int expectedSeconds)
        => Assert.Equal(TimeSpan.FromSeconds(expectedSeconds), CaptureRestart.DelayFor(attempt));

    [Fact]
    public void Session_names_are_per_windows_session_and_probe_is_separate()
    {
        var sid = Process.GetCurrentProcess().SessionId;
        Assert.Equal("FpsCounterSession-" + sid, PresentCapture.SessionName);
        Assert.Equal("FpsCounterProbeSession-" + sid, Probe.SessionName);
        Assert.NotEqual(PresentCapture.SessionName, Probe.SessionName);
    }
}
