using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.UnitTests;

/// <summary>Keeps everything an episode gives to its caller. A test can add its own handling.</summary>
internal sealed class RecordingListener : IEpisodeListener
{
    public List<WorldState> InitialStates { get; } = [];

    public List<EpisodeStep> Steps { get; } = [];

    public Action? OnStarted { get; init; }

    public Action<EpisodeStep>? OnStep { get; init; }

    public ValueTask OnStartedAsync(WorldState initialState)
    {
        InitialStates.Add(initialState);
        OnStarted?.Invoke();
        return ValueTask.CompletedTask;
    }

    public ValueTask OnStepAsync(EpisodeStep episodeStep)
    {
        Steps.Add(episodeStep);
        OnStep?.Invoke(episodeStep);
        return ValueTask.CompletedTask;
    }
}
