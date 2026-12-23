namespace AiSandBox.Simulation.Contracts;

public interface IStartLiveRun
{
    /// <summary>
    /// Starts one episode that is played in memory, and returns its id without waiting for it. It takes the place of one that
    /// has ended. Needs no database.
    /// </summary>
    /// <param name="settings">Of the episode.</param>
    /// <param name="seed">The seed of the episode is derived from it as for episode 1 of a series.</param>
    /// <exception cref="InvalidEpisodeSetupException">A setting is outside its limits.</exception>
    /// <exception cref="LiveRunStateException">Another live run is running.</exception>
    Guid Execute(LiveRunSettings settings, long seed);
}
