using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.Application;

/// <summary>
/// The save of a new series, training or experiment was refused, because another one has its <see cref="StartSeriesCommand.RequestKey"/> or
/// <see cref="StartTrainingCommand.RequestKey"/>, or that of an experiment. Nothing was saved. Not a loss of the database, and it never leaves the start.
/// </summary>
internal sealed class RequestKeyTakenException() : Exception("There is already one with this request key.");
