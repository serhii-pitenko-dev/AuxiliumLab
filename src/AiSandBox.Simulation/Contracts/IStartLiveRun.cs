namespace AiSandBox.Simulation.Contracts;

public interface IStartLiveRun
{
    /// <summary>
    /// Starts one episode that is played in memory, and returns its id without waiting for it. It takes the place of one that
    /// has ended. Needs the database only for a trained model, and only for the start.
    /// </summary>
    /// <param name="settings">
    /// Of the episode. A model that cannot be loaded is not refused: then the live run fails.
    /// </param>
    /// <param name="seed">The seed of the episode is derived from it as for episode 1 of a series.</param>
    /// <param name="useRadiusOfModel">
    /// With a trained model: no vision radius was asked for, so <see cref="LiveRunSettings.VisionRadius"/> is replaced.
    /// </param>
    /// <param name="useRadiusOfEnemyModel">The same for the enemies.</param>
    /// <param name="cancellationToken">Before the start: nothing is started.</param>
    /// <exception cref="InvalidEpisodeSetupException">
    /// A setting is outside its limits, or the model cannot be chosen or has another vision radius.
    /// </exception>
    /// <exception cref="LiveRunStateException">Another live run is running.</exception>
    /// <exception cref="DatabaseNotReadyException">The model cannot be read now.</exception>
    Task<Guid> ExecuteAsync(
        LiveRunSettings settings,
        long seed,
        bool useRadiusOfModel,
        bool useRadiusOfEnemyModel,
        CancellationToken cancellationToken);
}
