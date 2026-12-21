using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.UnitTests;

/// <summary>Keeps everything an episode gives to its caller.</summary>
internal sealed class RecordingListener : IEpisodeListener
{
    public List<WorldState> InitialStates { get; } = [];

    public List<EpisodeStep> Steps { get; } = [];

    public ValueTask OnStartedAsync(WorldState initialState)
    {
        InitialStates.Add(initialState);
        return ValueTask.CompletedTask;
    }

    public ValueTask OnStepAsync(EpisodeStep episodeStep)
    {
        Steps.Add(episodeStep);
        return ValueTask.CompletedTask;
    }
}
