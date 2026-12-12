namespace FpsCounter.Stats;

public enum FpsLevel { Good, Ok, Bad }

public static class FpsLevels
{
    public static FpsLevel Classify(double fps, int goodMin, int okMin)
        => fps >= goodMin ? FpsLevel.Good : fps >= okMin ? FpsLevel.Ok : FpsLevel.Bad;
}
