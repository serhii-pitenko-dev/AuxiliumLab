using AiSandBox.Api.Dtos;

namespace AiSandBox.UI.Web.Features.Training.Experiments;

/// <summary>
/// A row of Experiments. The same object for as long as the experiment is shown, so that a poll does not draw the row anew under
/// the mouse.
/// </summary>
internal sealed class ExperimentRow(ExperimentSummaryDto experiment)
{
    /// <summary>As it was at the last read.</summary>
    public ExperimentSummaryDto Experiment { get; set; } = experiment;
}
