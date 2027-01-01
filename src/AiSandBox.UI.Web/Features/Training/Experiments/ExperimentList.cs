using AiSandBox.Api.Dtos;
using AiSandBox.UI.Web.Shell;

namespace AiSandBox.UI.Web.Features.Training.Experiments;

/// <summary>The list of experiments: its page and the rows of it.</summary>
internal sealed class ExperimentList
{
    private const int PageSize = 20;

    public Paging Paging { get; } = new(PageSize);

    /// <summary>Null before the first answer.</summary>
    public IReadOnlyList<ExperimentRow>? Rows { get; private set; }

    /// <summary>Shows an answer.</summary>
    /// <returns>False when the page no longer exists; the last one that does has to be read.</returns>
    public bool Show(PagedListDto<ExperimentSummaryDto> answer)
    {
        if (!Paging.Accept(answer.Total))
        {
            return false;
        }

        Rows = [.. answer.Items.Select(GetRow)];
        return true;
    }

    private ExperimentRow GetRow(ExperimentSummaryDto experiment)
    {
        if (Rows?.FirstOrDefault(row => row.Experiment.Id == experiment.Id) is not { } known)
        {
            return new ExperimentRow(experiment);
        }

        known.Experiment = experiment;
        return known;
    }
}
