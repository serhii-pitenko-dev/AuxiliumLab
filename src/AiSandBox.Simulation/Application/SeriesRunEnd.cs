using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.Application;

/// <summary>How a run of a series ended.</summary>
/// <param name="State">
/// The saved state. Still <see cref="SeriesState.Running"/> after a cancel or a shutdown.
/// </param>
/// <param name="OthersStopped">The last transaction also stopped all other series, as asked by stop all.</param>
internal sealed record SeriesRunEnd(SeriesState State, bool OthersStopped)
    : QueueRunEnd(IsStillRunning: State == SeriesState.Running);
