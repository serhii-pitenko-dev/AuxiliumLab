namespace AiSandBox.Simulation.Contracts;

/// <summary>The program that chooses the actions of a training and learns from them. It works on one training at a time.</summary>
public interface ITrainer
{
    /// <summary>Answers within about 2 seconds, also when the trainer is off.</summary>
    Task<TrainerStatus> GetStatusAsync(CancellationToken cancellationToken);

    /// <summary>Starts a training. The caller disposes the session, whatever happens in it.</summary>
    /// <exception cref="TrainerNotAvailableException">It cannot be reached or is busy with another training.</exception>
    /// <exception cref="TrainerFailedException">It has reported an error or given no sign of life.</exception>
    Task<ITrainerSession> OpenAsync(TrainerStart start, CancellationToken cancellationToken);
}
