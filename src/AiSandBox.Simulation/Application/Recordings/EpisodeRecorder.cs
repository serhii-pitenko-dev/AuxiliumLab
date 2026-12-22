using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.Application.Recordings;

/// <summary>Keeps the course of one episode as long as its series has a free place for a recording.</summary>
internal sealed class EpisodeRecorder(RecordingPlaces places) : IEpisodeListener
{
    private WorldState? initialState;
    private List<EpisodeStep>? steps = [];

    /// <summary>The steps in memory. 0 after the last place was taken.</summary>
    internal int KeptSteps => steps?.Count ?? 0;

    public ValueTask OnStartedAsync(WorldState initialState)
    {
        this.initialState = initialState;
        return ValueTask.CompletedTask;
    }

    public ValueTask OnStepAsync(EpisodeStep episodeStep)
    {
        if (places.AnyFree)
        {
            steps?.Add(episodeStep);
        }
        else
        {
            steps = null;
            initialState = null;
        }

        return ValueTask.CompletedTask;
    }

    /// <summary>The recording as JSON, null when there is no place left for it. Called after the episode.</summary>
    public byte[]? Write() => places.AnyFree && initialState is not null && steps is not null
        ? RecordingFormat.WriteRecording(initialState, steps)
        : null;
}
