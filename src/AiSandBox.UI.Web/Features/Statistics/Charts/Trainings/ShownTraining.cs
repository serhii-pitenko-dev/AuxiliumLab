using AiSandBox.Api.Dtos;
using AiSandBox.UI.Web.Api;
using AiSandBox.UI.Web.Features.Statistics.Charts.Drawing;

namespace AiSandBox.UI.Web.Features.Statistics.Charts.Trainings;

/// <summary>
/// A training on the charts. After it was removed and added again it is another object, so that a late answer for the old one
/// changes nothing.
/// </summary>
/// <param name="id">Of the training.</param>
/// <param name="color">A number of <see cref="ChartColors"/>. It stays until the training is removed.</param>
/// <param name="name">Null when it is not known yet.</param>
/// <param name="sides">Those that learn, the hero first. Null when they are not known yet.</param>
/// <param name="variant">The number in its experiment. Null when it is in none or not known yet.</param>
public sealed class ShownTraining(
    long id, int color, string? name = null, IReadOnlyList<string>? sides = null, int? variant = null)
{
    /// <summary>Not the ones that are shown: when a training is added by its address, its sides are not known yet.</summary>
    private readonly HashSet<string> hidden = [];

    public long Id => id;

    public int Color => color;

    /// <summary>As it was at the last read.</summary>
    public string Name { get; private set; } = name ?? "Training";

    /// <summary>The saved number in its experiment, which a new name does not change.</summary>
    public int? Variant { get; private set; } = variant;

    /// <summary>For the legend: <c>Trial v2, variant 10, id 12</c>. Only the name can be shortened.</summary>
    public string ShortText => ChartTexts.GetShortName(Name, id, Mark);

    /// <summary>The same with the whole name, for the tooltip.</summary>
    public string FullText => ChartTexts.GetFullName(Name, id, Mark);

    /// <summary>Null when they are not known yet.</summary>
    public IReadOnlyList<string>? Sides { get; private set; } = sides;

    public IReadOnlyList<TrainingStageDto> Stages { get; private set; } = [];

    /// <summary>In the order of their numbers. The same object for as long as no point has come.</summary>
    public IReadOnlyList<TrainingPointDto> Points { get; private set; } = [];

    /// <summary>At least one read has succeeded.</summary>
    public bool IsRead { get; private set; }

    /// <summary>It has ended and all its points are here, so there is nothing more to read.</summary>
    public bool IsComplete { get; private set; }

    /// <summary>The next read asks for the points after this number. 0: for all.</summary>
    public int LastNumber { get; private set; }

    /// <summary>The sides with a line, the hero first.</summary>
    public IReadOnlyList<string> ShownSides => [.. (Sides ?? []).Where(IsShown)];

    private string Mark => Variant is { } number ? $", variant {number}" : "";

    public bool IsShown(string side) => !hidden.Contains(side);

    public void Show(string side) => hidden.Remove(side);

    public void Hide(string side) => hidden.Add(side);

    /// <summary>The next read gets everything again. Until then the old points stay.</summary>
    public void ReadAgain() => (LastNumber, IsComplete) = (0, false);

    /// <param name="training">Read before the points: when it has ended, they are all that there will be.</param>
    /// <param name="points">Those after <paramref name="after"/>.</param>
    /// <param name="after">What was <see cref="LastNumber"/> when they were asked for.</param>
    public void Take(TrainingDto training, IReadOnlyList<TrainingPointDto> points, int after)
    {
        Name = training.Name;
        Variant = training.Experiment?.Variant;
        Sides = [.. training.Sides.Select(side => side.Side)];
        Stages = training.Stages;
        if (after == 0)
        {
            Points = points;
        }
        else if (points.Count > 0)
        {
            Points = [.. Points, .. points];
        }

        LastNumber = Points.Count > 0 ? Points[^1].Number : 0;
        IsRead = true;
        IsComplete = training.State is TrainingStates.Completed or TrainingStates.Failed;
    }
}
