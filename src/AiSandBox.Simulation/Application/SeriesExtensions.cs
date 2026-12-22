using AiSandBox.Simulation.Contracts;
using AiSandBox.Simulation.Domain;

namespace AiSandBox.Simulation.Application;

internal static class SeriesExtensions
{
    /// <summary>
    /// Stops a series that has no run. It can still be saved as running: a start that was given up can be committed after
    /// the recovery has looked. Such a series has no run, so it counts as interrupted, although that is not saved yet.
    /// </summary>
    /// <exception cref="SeriesStateException">The series is stopped or has ended.</exception>
    public static void StopWithoutRun(this Series series)
    {
        if (series.State == SeriesState.Running)
        {
            series.Interrupt();
        }

        series.Stop();
    }
}
