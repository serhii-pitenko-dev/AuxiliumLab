namespace AiSandBox.Simulation.Contracts;

/// <summary>
/// One training in the trainer. The calls come one after another: for every stage <see cref="StartStageAsync"/>, then
/// <see cref="StepAsync"/> as long as the stage is played, and <see cref="FinishStageAsync"/> with its last step. The lists and
/// inputs of a call must not change until it has returned; after that the caller can use their memory again.
/// <para>
/// The trainer keeps every decision until it is completed. In a step it first takes in the completed decisions, then lets every
/// side learn that has enough of them, and then chooses the actions. A new stage begins without any decision.
/// </para>
/// <para>
/// Every call can throw <see cref="TrainerFailedException"/>, also for an answer that does not fit: then nothing of it is
/// returned. After an exception or a cancelled call the session can only be disposed. Disposing never throws and always ends the
/// training in the trainer, which can still be busy for some seconds when it was learning.
/// </para>
/// </summary>
public interface ITrainerSession : IAsyncDisposable
{
    /// <summary>What the trainer has reported at the start.</summary>
    TrainerStarted Start { get; }

    /// <param name="deciders">The actors that decide first. Can be empty.</param>
    Task<TrainerActions> StartStageAsync(
        TrainerStage stage, IReadOnlyList<DecidingActor> deciders, CancellationToken cancellationToken);

    /// <summary>When a side has enough decisions, the trainer learns before it answers.</summary>
    Task<TrainerActions> StepAsync(TrainerStep gameSteps, CancellationToken cancellationToken);

    /// <summary>
    /// The last step of the stage; the trainer learns from the rest. The deciding actors get no action, but have to be given: the
    /// value of their inputs stands for the time after the last completed decisions.
    /// </summary>
    Task<TrainerModels> FinishStageAsync(TrainerStep gameSteps, CancellationToken cancellationToken);
}
