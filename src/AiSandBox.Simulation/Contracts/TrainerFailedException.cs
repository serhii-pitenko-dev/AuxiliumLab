using AiSandBox.SharedKernel;

namespace AiSandBox.Simulation.Contracts;

/// <summary>The trainer has reported an error, or the exchange with it has failed.</summary>
/// <param name="text">
/// Of the trainer, as it came. Null when it has reported none, for example when the connection broke or was silent. Not a part
/// of the message, because it must not get into the answers of the API.
/// </param>
public sealed class TrainerFailedException(string problem, string? text = null, Exception? innerException = null)
    : AppException(ErrorCodes.TrainerFailed, $"The trainer has failed: {problem}.", innerException)
{
    public string? Text { get; } = text;
}
