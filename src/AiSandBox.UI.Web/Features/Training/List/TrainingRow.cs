using AiSandBox.Api.Dtos;

namespace AiSandBox.UI.Web.Features.Training.List;

/// <summary>
/// A row of Trainings. The same object for as long as the training is shown, so that a poll does not draw the row anew under
/// the mouse.
/// </summary>
internal sealed class TrainingRow(TrainingSummaryDto training)
{
    /// <summary>As it was at the last read.</summary>
    public TrainingSummaryDto Training { get; set; } = training;
}
