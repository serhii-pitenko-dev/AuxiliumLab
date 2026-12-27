using AiSandBox.Api.Dtos;
using AiSandBox.UI.Web.Features.Statistics.Charts.Drawing;
using AiSandBox.UI.Web.Shell;

namespace AiSandBox.UI.Web.Features.Statistics.Charts.Trainings;

/// <summary>What the vertical axis can show of a point of a training. Shares are 0 to 1 and calculated from the counts.</summary>
public sealed class TrainingValue : IAxisChoice
{
    private const string NoEndedEpisodes = "no ended episodes";

    private static readonly ChartScale Share = new(0, 1, 0.2);

    public static readonly TrainingValue Success = new()
    {
        Name = "Success",
        IsOfSide = true,
        Get = (point, side) => Divide(side == ActorSides.Hero ? point.Exits : point.Catches, point.Episodes),
        Format = ChartTexts.Percent,
        FixedScale = Share,
    };

    public static readonly TrainingValue FoundExits = CreateShare("Found exits", point => point.Exits);
    public static readonly TrainingValue Caught = CreateShare("Caught", point => point.Catches);
    public static readonly TrainingValue TurnLimit = CreateShare("Turn limit", point => point.TurnLimits);

    public static readonly TrainingValue AverageSteps = new()
    {
        Name = "Average steps",
        IsOfSide = false,
        Get = (point, _) => Divide(point.Steps, point.Episodes),
        Format = Shell.Format.OneDecimal,
        FixedScale = null,
    };

    public static readonly TrainingValue AverageReward = new()
    {
        Name = "Average reward",
        IsOfSide = true,
        Get = (point, side) => Find(point, side) is { } figures ? Divide(figures.RewardSum, figures.RewardEpisodes) : null,
        Format = Shell.Format.TwoDecimals,
        FixedScale = null,
    };

    public static readonly TrainingValue Randomness = new()
    {
        Name = "Randomness",
        IsOfSide = true,
        Get = (point, side) => Find(point, side)?.Randomness,
        Format = ChartTexts.Percent,
        FixedScale = Share,
    };

    /// <summary>It has no lowest value. What is below -100% is drawn on the edge.</summary>
    public static readonly TrainingValue Prediction = new()
    {
        Name = "Prediction",
        IsOfSide = true,
        Get = (point, side) => Find(point, side)?.Prediction,
        Format = ChartTexts.Percent,
        FixedScale = new ChartScale(-1, 1, 0.5),
    };

    public static readonly TrainingValue BlockedSteps = CreateCounted(
        CollisionTexts.BlockedSteps,
        (point, sums) => new CountedShareDto(sums.BlockedSteps, point.Steps),
        share => CollisionTexts.GetBlockedSteps(share, NoEndedEpisodes));

    public static readonly TrainingValue WalkedIntoEnemy = CreateCounted(
        CollisionTexts.WalkedIntoEnemy,
        (point, sums) => new CountedShareDto(sums.WalkedIntoEnemy, point.Catches),
        share => CollisionTexts.GetWalkedIntoEnemy(share, CollisionTexts.NoCaughtEpisode));

    public static readonly TrainingValue EnemiesInEachOthersWay = CreateCounted(
        CollisionTexts.EnemiesInEachOthersWay,
        (_, sums) => new CountedShareDto(sums.EnemyStepsBlockedByEnemy, sums.EnemySteps),
        share => CollisionTexts.GetEnemiesInEachOthersWay(share, CollisionTexts.NoEnemySteps));

    /// <summary>The default first.</summary>
    public static readonly IReadOnlyList<TrainingValue> All =
    [
        Success, FoundExits, Caught, TurnLimit, AverageSteps, AverageReward, Randomness, Prediction, BlockedSteps, WalkedIntoEnemy,
        EnemiesInEachOthersWay,
    ];

    private TrainingValue()
    {
    }

    public required string Name { get; init; }

    /// <summary>Every side has its own one. Otherwise it is one of the whole training.</summary>
    public required bool IsOfSide { get; init; }

    /// <summary>Of a point and a side that learns. Null when the point has no such value, which is not 0.</summary>
    public required Func<TrainingPointDto, string, double?> Get { get; init; }

    /// <summary>For the tooltip.</summary>
    public required Func<double, string> Format { get; init; }

    /// <summary>The numbers behind the value of a point, for the tooltip. Null when there are none to show.</summary>
    public Func<TrainingPointDto, string?> GetDetail { get; init; } = _ => null;

    /// <summary>
    /// Why no point of a training has this value, null when one has it. Only for values that the points of an earlier version do
    /// not have.
    /// </summary>
    public Func<IReadOnlyList<TrainingPointDto>, string?> GetMissingReason { get; init; } = _ => null;

    /// <summary>Null when the axis fits the data. Only shares have a fixed one.</summary>
    public required ChartScale? FixedScale { get; init; }

    /// <param name="value">Of a line of the grid.</param>
    /// <param name="step">Between two of them.</param>
    public string FormatLabel(double value, double step) =>
        FixedScale is null ? ChartTexts.Label(value, step) : ChartTexts.PercentLabel(value);

    private static TrainingValue CreateShare(string name, Func<TrainingPointDto, long> getPart) => new()
    {
        Name = name,
        IsOfSide = false,
        Get = (point, _) => Divide(getPart(point), point.Episodes),
        Format = ChartTexts.Percent,
        FixedScale = Share,
    };

    /// <summary>One for the training. Its points can have been saved before the collisions were counted.</summary>
    private static TrainingValue CreateCounted(
        string name,
        Func<TrainingPointDto, CollisionSumsDto, CountedShareDto> getShare,
        Func<CountedShareDto?, FigureText> getText)
    {
        return new TrainingValue
        {
            Name = name,
            IsOfSide = false,
            Get = (point, _) => Find(point)?.Value,
            Format = ChartTexts.Percent,
            FixedScale = Share,
            GetDetail = point => getText(Find(point)).Detail,
            GetMissingReason = points =>
                points.Count == 0 ? "no points"
                : points.Any(point => Find(point)?.Value is not null) ? null
                // Of a point that was counted, when there is one: then the numbers are not missing.
                : getText(points.Select(Find).FirstOrDefault(share => share is not null)).Reason,
        };

        CountedShareDto? Find(TrainingPointDto point) => point.Collisions is { } sums ? getShare(point, sums) : null;
    }

    private static double? Divide(double part, long whole) => whole == 0 ? null : part / whole;

    private static TrainingPointSideDto? Find(TrainingPointDto point, string side) =>
        point.Sides.FirstOrDefault(figures => figures.Side == side);
}
