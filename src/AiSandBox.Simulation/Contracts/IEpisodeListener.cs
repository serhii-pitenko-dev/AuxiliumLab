namespace AiSandBox.Simulation.Contracts;

/// <summary>
/// Gets the course of one episode. The engine waits for each call before it goes on; an exception ends the episode and
/// reaches the caller of <see cref="IEpisodeRunner"/> unchanged.
/// </summary>
public interface IEpisodeListener
{
    /// <summary>Called once, before the first decision.</summary>
    ValueTask OnStartedAsync(WorldState initialState);

    /// <summary>Called after each applied step, also the last one.</summary>
    ValueTask OnStepAsync(EpisodeStep episodeStep);
}
