using AiSandBox.Api.Dtos;
using AiSandBox.UI.Web.Features.Statistics.Charts.Drawing;
using AiSandBox.UI.Web.Shell;

namespace AiSandBox.UI.Web.Features.Statistics.Charts.Trainings;

/// <summary>What the horizontal axis can show: where a point is in its training. It belongs to the training, not to a side.</summary>
public sealed class TrainingAxis : IAxisChoice
{
    public static readonly TrainingAxis Time = new()
    {
        Name = "Training time",
        Get = point => point.RunningMilliseconds,
        Format = value => ChartTexts.Time(value),
        FormatLabel = (value, _) => ChartTexts.TimeLabel(value),
        GetScale = ChartScale.TimeFromZero,
    };

    public static readonly TrainingAxis Episodes = CreateCount("Episodes", point => point.TotalEpisodes);

    /// <summary>Of the hero.</summary>
    public static readonly TrainingAxis Steps = CreateCount("Steps", point => point.TotalSteps);

    /// <summary>The default first.</summary>
    public static readonly IReadOnlyList<TrainingAxis> All = [Time, Episodes, Steps];

    private TrainingAxis()
    {
    }

    public required string Name { get; init; }

    public required Func<TrainingPointDto, long> Get { get; init; }

    /// <summary>For the tooltip.</summary>
    public required Func<long, string> Format { get; init; }

    /// <summary>Of a line of the grid: the value and the step between the lines.</summary>
    public required Func<double, double, string> FormatLabel { get; init; }

    /// <summary>From 0 to a value, with about so many steps.</summary>
    public required Func<double, int, ChartScale> GetScale { get; init; }

    private static TrainingAxis CreateCount(string name, Func<TrainingPointDto, long> get) => new()
    {
        Name = name,
        Get = get,
        Format = Shell.Format.Count,
        FormatLabel = ChartTexts.Label,
        GetScale = ChartScale.FromZero,
    };
}
