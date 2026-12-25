using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.Application;

/// <summary>
/// The run of a series or a training that was saved as running. Never takes the lock of <see cref="QueueCoordinator"/>, because a
/// command holds it while it waits for the end of the run.
/// </summary>
internal interface IQueueRun
{
    QueueItemKind Kind { get; }

    /// <summary>Of the series or the training.</summary>
    long Id { get; }

    /// <summary>
    /// Ends when nothing plays any more and the end is saved. The only exception is <see cref="DatabaseLostException"/>: then
    /// everything unsaved was dropped.
    /// </summary>
    Task<QueueRunEnd> Completion { get; }

    /// <summary>Asks the run to end, because Host goes down.</summary>
    void Shutdown();

    /// <summary>Asks the run to end without another save, because the series or the training will be deleted.</summary>
    void Cancel();

    /// <summary>Somebody else noticed that the database is lost.</summary>
    void LoseDatabase(string reason);
}
