using AiSandBox.Simulation.Domain;
using Microsoft.Extensions.Logging;

namespace AiSandBox.Simulation.Application.Experiments;

/// <summary>The messages about experiments. Their trainings have those of every training.</summary>
internal static partial class ExperimentLog
{
    public static void Accepted(this ILogger logger, Experiment experiment) => logger.ExperimentAccepted(
        experiment.Id, experiment.Name, experiment.VariantCount, string.Join(", ", experiment.VaryingSettings));

    public static void Deleted(this ILogger logger, Experiment experiment) =>
        logger.ExperimentDeleted(experiment.Id, experiment.Name);

    [LoggerMessage(
        LogLevel.Information, "Experiment {ExperimentId} accepted: {Name}, {Variants} variants, varying {VaryingSettings}")]
    private static partial void ExperimentAccepted(
        this ILogger logger, long experimentId, string name, int variants, string varyingSettings);

    [LoggerMessage(LogLevel.Information, "Experiment {ExperimentId} deleted with its last training: {Name}")]
    private static partial void ExperimentDeleted(this ILogger logger, long experimentId, string name);
}
