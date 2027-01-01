using AiSandBox.Api.Dtos;
using AiSandBox.UI.Web.Shell;

namespace AiSandBox.UI.Web.Features.Training.List;

/// <summary>The list of trainings: its page and the rows of it.</summary>
internal sealed class TrainingTable
{
    private const int PageSize = 20;

    public Paging Paging { get; } = new(PageSize);

    public RowSelection Selection { get; } = new();

    /// <summary>Null before the first answer.</summary>
    public IReadOnlyList<TrainingRow>? Rows { get; private set; }

    /// <summary>Shows an answer.</summary>
    /// <returns>False when the page no longer exists; the last one that does has to be read.</returns>
    public bool Show(PagedListDto<TrainingSummaryDto> answer)
    {
        if (!Paging.Accept(answer.Total))
        {
            return false;
        }

        Rows = [.. answer.Items.Select(GetRow)];
        return true;
    }

    private TrainingRow GetRow(TrainingSummaryDto training)
    {
        if (Rows?.FirstOrDefault(row => row.Training.Id == training.Id) is not { } known)
        {
            return new TrainingRow(training);
        }

        known.Training = training;
        return known;
    }
}
