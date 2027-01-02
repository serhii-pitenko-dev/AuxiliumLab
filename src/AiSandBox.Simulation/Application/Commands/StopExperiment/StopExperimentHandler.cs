using AiSandBox.Simulation.Application.Experiments;
using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.Application.Commands.StopExperiment;

internal sealed class StopExperimentHandler(VariantDeletion variants) : IStopExperiment
{
    public Task ExecuteAsync(long id, CancellationToken cancellationToken) =>
        variants.ExecuteAsync(id, includesEnded: false, cancellationToken);
}
