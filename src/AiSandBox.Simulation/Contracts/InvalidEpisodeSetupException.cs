using AiSandBox.SharedKernel;

namespace AiSandBox.Simulation.Contracts;

public sealed class InvalidEpisodeSetupException(string setting, string message)
    : AppException(ErrorCodes.InvalidEpisodeSetup, message)
{
    /// <summary>
    /// The name of the property that is not valid: of <see cref="EpisodeSetup"/>, <see cref="MapSettings"/>,
    /// <see cref="SeriesSettings"/>, <see cref="RecordingSettings"/>, <see cref="StartSeriesCommand"/>,
    /// <see cref="PresetSettings"/>, <see cref="Preset"/> (its name), <see cref="LiveRunSettings"/>,
    /// <see cref="TrainingSettings"/> (of a part like <c>Enemies.Count</c>), <see cref="TrainingStageSettings"/> (after the place of the stage, for example
    /// <c>Stages[1].MaxTurns</c>), <see cref="StartTrainingCommand"/> or <see cref="StepRange"/>.
    /// Every problem of a ready state has the name of its source: <see cref="EpisodeSetup.InitialState"/>,
    /// <see cref="StartSeriesCommand.Map"/> or <see cref="StartSeriesCommand.StartFrom"/>.
    /// <see cref="EpisodeSetup.Map"/> also when both sources of the world or none are given.
    /// </summary>
    public string Setting { get; } = setting;
}
