namespace AiSandBox.Simulation.Contracts;

/// <summary>How a series was made.</summary>
public enum SeriesOrigin
{
    /// <summary>Started as a series, also with one episode.</summary>
    Series,

    /// <summary>Made by saving a live run.</summary>
    LiveRun,
}
