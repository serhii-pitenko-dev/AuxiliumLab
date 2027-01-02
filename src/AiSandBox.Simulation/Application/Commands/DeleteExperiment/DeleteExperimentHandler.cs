using AiSandBox.Simulation.Application.Experiments;
using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.Application.Commands.DeleteExperiment;

internal sealed class DeleteExperimentHandler(VariantDeletion variants) : IDeleteExperiment
{
    public Task ExecuteAsync(long id, CancellationToken cancellationToken) =>
        variants.ExecuteAsync(id, includesEnded: true, cancellationToken);
}
