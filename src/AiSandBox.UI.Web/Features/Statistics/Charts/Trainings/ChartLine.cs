using AiSandBox.Api.Dtos;
using AiSandBox.UI.Web.Features.Statistics.Charts.Drawing;

namespace AiSandBox.UI.Web.Features.Statistics.Charts.Trainings;

/// <summary>What is drawn as one line: one side of a training, or the training as a whole.</summary>
public sealed record ChartLine
{
    /// <summary>The same for as long as the line is on the chart.</summary>
    public required string Key { get; init; }

    /// <summary>For the legend.</summary>
    public required string ShortName { get; init; }

    /// <summary>For the tooltip.</summary>
    public required string FullName { get; init; }

    /// <summary>A number of <see cref="ChartColors"/>.</summary>
    public required int Color { get; init; }

    /// <summary>The line of the enemies has the colour of that of the hero.</summary>
    public required bool IsDashed { get; init; }

    /// <summary>One of <see cref="ActorSides"/>.</summary>
    public required string Side { get; init; }

    public required IReadOnlyList<TrainingPointDto> Points { get; init; }

    public required IReadOnlyList<TrainingStageDto> Stages { get; init; }

    /// <summary>The lines of a value, in the order in which the trainings were added.</summary>
    public static IReadOnlyList<ChartLine> GetAll(TrainingSet trainings, TrainingValue value) =>
    [
        .. trainings.Items.SelectMany(training => value.IsOfSide
            ? training.ShownSides.Select(side => Create(training, side, $", {ChartTexts.GetSide(side)}"))
            // In the colour of the first side that is shown.
            : training.ShownSides.Take(1).Select(side => Create(training, side, ""))),
    ];

    private static ChartLine Create(ShownTraining training, string side, string sideText) => new()
    {
        Key = $"{training.Id} {side}",
        ShortName = ChartTexts.GetShortName(training.Name, training.Id) + sideText,
        FullName = ChartTexts.GetFullName(training.Name, training.Id) + sideText,
        Color = training.Color,
        IsDashed = side == ActorSides.Enemy,
        Side = side,
        Points = training.Points,
        Stages = training.Stages,
    };
}
