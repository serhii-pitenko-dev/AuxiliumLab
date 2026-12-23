using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.Application.Queries.GetDefaultThreads;

internal sealed class GetDefaultThreadsHandler(ISeriesConfiguration configuration, ProcessorCount processors)
    : IGetDefaultThreads
{
    public int Execute() => Math.Clamp(configuration.GetThreads().Used, SeriesLimits.MinThreads, processors.Value);
}
