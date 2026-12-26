using AiSandBox.Api.Dtos;
using AiSandBox.UI.Web.Features.Statistics.Charts.Drawing;

namespace AiSandBox.UI.Web.Features.Statistics.Charts.Runs;

/// <summary>A series on the charts. After it was removed and added again it is another object, like a training.</summary>
public sealed class ShownRun(long id)
{
    public long Id => id;

    /// <summary>As they were at the last read. Null before the first one.</summary>
    public SeriesFiguresDto? Figures { get; set; }

    /// <summary>The fill of its pair of brains, a number of <see cref="ChartColors"/>.</summary>
    public int Fill { get; set; }
}
