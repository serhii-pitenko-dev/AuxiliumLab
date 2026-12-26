using AiSandBox.Api.Dtos;

namespace AiSandBox.UI.Web.Features.Statistics.Charts.Trainings;

/// <summary>A point that has a value.</summary>
/// <param name="Point">Where it comes from.</param>
/// <param name="X">The horizontal value.</param>
/// <param name="Y">The vertical value, also when it is outside of the axis.</param>
/// <param name="IsFirstOfStage">No point of its stage is drawn before it.</param>
public readonly record struct LinePoint(TrainingPointDto Point, long X, double Y, bool IsFirstOfStage);

/// <summary>The values of a line on the chosen axes. A point without a value is left out.</summary>
public sealed class LineValues
{
    private LineValues(IReadOnlyList<LinePoint> points) => Points = points;

    /// <summary>In the order of their numbers.</summary>
    public IReadOnlyList<LinePoint> Points { get; }

    public static LineValues Create(
        IReadOnlyList<TrainingPointDto> source, string side, TrainingAxis horizontal, TrainingValue vertical)
    {
        var points = new List<LinePoint>(source.Count);
        int? stage = null;
        foreach (var point in source)
        {
            if (vertical.Get(point, side) is { } value && double.IsFinite(value))
            {
                points.Add(new LinePoint(point, horizontal.Get(point), value, point.Stage != stage));
                stage = point.Stage;
            }
        }

        return new LineValues(points);
    }
}
