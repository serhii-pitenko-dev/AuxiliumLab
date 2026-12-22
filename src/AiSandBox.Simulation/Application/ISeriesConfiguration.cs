namespace AiSandBox.Simulation.Application;

/// <summary>The configured settings of a series. Every call reads the current values.</summary>
internal interface ISeriesConfiguration
{
    /// <summary>
    /// The threads of a series without a number of its own, as configured: the caller brings the number within the limits
    /// of this computer.
    /// </summary>
    int GetThreads();

    /// <summary>The number of failed episodes that ends a series, at least 1.</summary>
    int GetFailedEpisodesLimit();
}
