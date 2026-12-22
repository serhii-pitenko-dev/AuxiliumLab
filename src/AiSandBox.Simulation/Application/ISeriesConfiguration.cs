namespace AiSandBox.Simulation.Application;

/// <summary>
/// The configured settings of a series. Every call reads the current values. A wrong value is returned, not logged: the
/// caller logs it when the value is really used.
/// </summary>
internal interface ISeriesConfiguration
{
    /// <summary>
    /// The threads of a series without a number of its own, as configured: the caller brings the number within the limits
    /// of this computer.
    /// </summary>
    SeriesSetting GetThreads();

    /// <summary>The number of failed episodes that ends a series, at least 1.</summary>
    SeriesSetting GetFailedEpisodesLimit();
}

/// <param name="Key">The key in the configuration.</param>
/// <param name="Used">The value to use.</param>
/// <param name="NotANumber">The configured value when it is not a whole number, otherwise null.</param>
/// <param name="TooLow">The configured value when it is too low, otherwise null.</param>
internal sealed record SeriesSetting(string Key, int Used, string? NotANumber = null, int? TooLow = null);
