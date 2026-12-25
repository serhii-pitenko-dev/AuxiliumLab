namespace AiSandBox.Simulation.Contracts;

/// <summary>
/// One training in the trainer. The calls come one after another: for every stage <see cref="StartStageAsync"/>, then
/// <see cref="StepAsync"/> for every step, and <see cref="FinishStageAsync"/> for the last one. The numbers of a call must not
/// change until it has returned; after that the caller can use their memory again.
/// <para>
/// Every call can throw <see cref="TrainerFailedException"/>. After an exception or a cancelled call the session can only be
/// disposed. Disposing never throws and always ends the training in the trainer, which can still be busy for some seconds
/// when it was learning.
/// </para>
/// </summary>
public interface ITrainerSession : IAsyncDisposable
{
    /// <summary>What the trainer has reported at the start.</summary>
    TrainerStarted Start { get; }

    /// <param name="inputs">The first input of every game, game after game.</param>
    /// <returns>The first action of every game.</returns>
    Task<IReadOnlyList<ActorAction>> StartStageAsync(
        TrainerStage stage, ReadOnlyMemory<float> inputs, CancellationToken cancellationToken);

    /// <summary>With the last step of a rollout the trainer learns before it answers.</summary>
    /// <returns>The next action of every game.</returns>
    Task<IReadOnlyList<ActorAction>> StepAsync(TrainerStep gameSteps, CancellationToken cancellationToken);

    /// <summary>Gives the last step of the last rollout of the stage. The trainer learns from the rollout.</summary>
    /// <returns>The model of the stage, an ONNX file. It has not been checked.</returns>
    Task<byte[]> FinishStageAsync(TrainerStep gameSteps, CancellationToken cancellationToken);
}
