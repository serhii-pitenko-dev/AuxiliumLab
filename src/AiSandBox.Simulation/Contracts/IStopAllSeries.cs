namespace AiSandBox.Simulation.Contracts;

public interface IStopAllSeries
{
    /// <summary>Stops the running, the interrupted and all queued series in one operation. Trainings go on.</summary>
    /// <exception cref="DatabaseNotReadyException">The database cannot be used now; nothing was changed.</exception>
    /// <exception cref="DatabaseLostException">Lost while saving; whether the command has happened is unknown.</exception>
    Task ExecuteAsync(CancellationToken cancellationToken);
}
