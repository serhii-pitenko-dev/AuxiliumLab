using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.Application;

/// <summary>
/// The save of a new series was refused, because another one has its <see cref="StartSeriesCommand.RequestKey"/>. Nothing was
/// saved. Not a loss of the database, and it never leaves the start of a series.
/// </summary>
internal sealed class RequestKeyTakenException() : Exception("There is already a series with this request key.");
