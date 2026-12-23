namespace AiSandBox.Simulation.Contracts;

/// <summary>
/// The limits of the settings that only a series has, each value included. The most threads are
/// <see cref="ProcessorCount"/>.
/// </summary>
public static class SeriesLimits
{
    public const int MinEpisodes = 1;
    public const int MaxEpisodes = 1_000_000;
    public const int MinThreads = 1;

    /// <summary>The length of <see cref="StartSeriesCommand.RequestKey"/>.</summary>
    public const int MinRequestKeyLength = 1;
    public const int MaxRequestKeyLength = 100;
}
