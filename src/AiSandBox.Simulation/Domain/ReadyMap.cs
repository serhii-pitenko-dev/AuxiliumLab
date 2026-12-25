using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.Domain;

/// <summary>A valid map that all episodes of a series get.</summary>
internal sealed class ReadyMap
{
    private ReadyMap(WorldState state, RecordingStep? from)
    {
        State = state;
        Source = new ReadyMapSource
        {
            Width = state.Width,
            Height = state.Height,
            EnemyCount = state.CountEnemies(),
            From = from,
        };
    }

    public WorldState State { get; }

    public ReadyMapSource Source { get; }

    /// <param name="state">Is copied.</param>
    /// <param name="from">The step of a recording that has this state. Null when the state was given as it is.</param>
    /// <exception cref="InvalidEpisodeSetupException">
    /// The state is not valid. The setting is <see cref="StartSeriesCommand.StartFrom"/> or
    /// <see cref="StartSeriesCommand.Map"/>.
    /// </exception>
    public static ReadyMap Create(WorldState state, RecordingStep? from)
    {
        var setting = from is null ? nameof(StartSeriesCommand.Map) : nameof(StartSeriesCommand.StartFrom);
        return new ReadyMap(EpisodeSetupValidator.CopyValid(state, setting), from);
    }
}
