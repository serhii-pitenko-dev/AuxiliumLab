using AiSandBox.SharedKernel;

namespace AiSandBox.Simulation.Contracts;

public sealed class InvalidEpisodeSetupException(string setting, string message)
    : AppException(ErrorCodes.InvalidEpisodeSetup, message)
{
    /// <summary>
    /// The name of the property that is not valid: of <see cref="EpisodeSetup"/>, <see cref="MapSettings"/>,
    /// <see cref="SeriesSettings"/> or <see cref="StartSeriesCommand"/>.
    /// <see cref="EpisodeSetup.InitialState"/> for every problem of a ready state, <see cref="EpisodeSetup.Map"/> when
    /// both sources of the world or none are given.
    /// </summary>
    public string Setting { get; } = setting;
}
