using FpsCounter.Stats;

namespace FpsCounter.Tests;

public class FpsLevelTests
{
    [Theory]
    [InlineData(60, FpsLevel.Good)]
    [InlineData(59.9, FpsLevel.Ok)]
    [InlineData(30, FpsLevel.Ok)]
    [InlineData(29.9, FpsLevel.Bad)]
    public void Classify_uses_thresholds(double fps, FpsLevel expected)
        => Assert.Equal(expected, FpsLevels.Classify(fps, 60, 30));
}
