namespace AiSandBox.Simulation.Contracts;

public interface IEpisodeRunner
{
    /// <summary>
    /// Runs one episode and returns its result. Episodes share no state, so several can run at the same time.
    /// The run is synchronous as long as the brain and the listener are: then all the work is done before the task is
    /// returned. A caller that wants parallel episodes starts them on its own threads.
    /// </summary>
    /// <exception cref="InvalidEpisodeSetupException">The setup is not valid; nothing was run.</exception>
    /// <exception cref="InvalidDecisionException">The decisions of a step are not valid; the step was not applied.</exception>
    /// <exception cref="OperationCanceledException">
    /// The episode was cancelled before its last step was applied. After the last step the result is returned.
    /// </exception>
    Task<EpisodeResult> RunAsync(EpisodeSetup setup, IEpisodeListener listener, CancellationToken cancellationToken);
}
