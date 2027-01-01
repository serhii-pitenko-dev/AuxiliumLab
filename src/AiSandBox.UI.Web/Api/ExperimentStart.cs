using AiSandBox.Api.Dtos;

namespace AiSandBox.UI.Web.Api;

/// <summary>One start of an experiment with its request key.</summary>
internal sealed class ExperimentStart(StartExperimentDto experiment) : RepeatableStart
{
    public StartExperimentDto Experiment { get; } = experiment;
}
