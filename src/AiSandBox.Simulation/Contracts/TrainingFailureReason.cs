namespace AiSandBox.Simulation.Contracts;

/// <summary>Why a training is <see cref="TrainingState.Failed"/>. The numbers are saved in the database.</summary>
public enum TrainingFailureReason
{
    /// <summary>The trainer could not be reached, or was not free in time, when it was the turn of the training.</summary>
    TrainerNotAvailable = 1,

    /// <summary>The trainer has reported an error, was gone or silent, or has sent a model that cannot be used.</summary>
    TrainerFailed = 2,

    /// <summary>Host or the database went down while the training ran.</summary>
    Interrupted = 3,

    /// <summary>An exception in Host while it played or saved.</summary>
    EngineFailed = 4,
}
