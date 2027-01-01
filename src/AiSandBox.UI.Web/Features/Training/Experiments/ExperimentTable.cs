using AiSandBox.Api.Dtos;
using AiSandBox.UI.Web.Api;
using AiSandBox.UI.Web.Features.EpisodeForms;
using AiSandBox.UI.Web.Features.Series;
using AiSandBox.UI.Web.Features.Training.Start;
using AiSandBox.UI.Web.Shell;

namespace AiSandBox.UI.Web.Features.Training.Experiments;

/// <summary>
/// The table with the variants of one experiment: its columns, its order, and which success is the best. The order that the user has
/// chosen stays when a read brings new data.
/// </summary>
internal sealed class ExperimentTable
{
    public const string VariantKey = "Variant";
    public const string StateKey = "State";
    public const string FoundExitsKey = "FoundExits";
    public const string CatchesKey = "Catches";
    public const string StepsKey = "Steps";
    public const string StagesKey = "Stages";
    public const string RunningTimeKey = "RunningTime";

    private const string Success =
        "Over the latest ended episodes of the last finished stage, as on the page of the training. The sum of the rewards is not "
        + "shown: it depends on the rewards that were set, so it cannot be compared between variants.";

    private string sortKey = VariantKey;

    /// <summary>The user has clicked the header a second time.</summary>
    private bool isReversed;

    public IReadOnlyList<ExperimentColumn> Columns { get; private set; } = [];

    /// <summary>In the chosen order.</summary>
    public IReadOnlyList<ExperimentVariantDto> Rows { get; private set; } = [];

    public void Show(ExperimentDto experiment)
    {
        Columns = GetColumns(experiment);
        Rows = experiment.Variants;
        Sort();
    }

    /// <summary>A click on a header: first its own direction, then the other one.</summary>
    public void SortBy(string key)
    {
        (sortKey, isReversed) = (key, key == sortKey && !isReversed);
        Sort();
    }

    /// <summary>The value of <c>aria-sort</c>.</summary>
    public string GetDirection(ExperimentColumn column) =>
        column.Key != sortKey ? "none" : column.IsLargestFirst != isReversed ? "descending" : "ascending";

    /// <summary>
    /// It has the highest success of all variants that are completed with all stages, which are at least two. Compared are the shares
    /// themselves: different ones of up to 1,000 episodes are different numbers, and equal ones are equal.
    /// </summary>
    public bool IsBest(ExperimentColumn column, ExperimentVariantDto variant)
    {
        var full = Rows.Where(IsFull).ToList();
        return column.HasBest && full.Count > 1 && IsFull(variant)
            && column.GetValue(variant) is { } value && value.Equals(full.Max(column.GetValue));
    }

    /// <summary>
    /// The settings that change the game itself and really differ between the variants that are left. A vision radius counts also when
    /// only the models give different ones, and the value of the enemies only when a stage gets another number from it.
    /// </summary>
    public static IReadOnlyList<string> GetDifferentConditions(ExperimentDto experiment) =>
    [
        .. experiment.GameSettings
            .SelectMany(setting => setting switch
            {
                VaryingSettings.ActorBrain => [setting, VaryingSettings.VisionRadius],
                VaryingSettings.EnemyBrain => [setting, VaryingSettings.EnemyVisionRadius],
                _ => new[] { setting },
            })
            .Distinct()
            .Where(setting => experiment.Variants.Select(variant => GetCondition(variant.Training, setting)).Distinct().Count() > 1),
    ];

    private static string GetCondition(TrainingDto training, string setting) => setting switch
    {
        // Two models are different ones also with the same name.
        VaryingSettings.ActorBrain => GetBrain(training, ActorSides.Hero),
        VaryingSettings.EnemyBrain => GetBrain(training, ActorSides.Enemy),
        VaryingSettings.EnemyValue => string.Join(' ', training.Stages.Select(stage => stage.EnemyCount)),
        _ => SavedSettings.GetNumber(training, setting)?.ToString("G29", Format.Culture) ?? "",
    };

    private static string GetBrain(TrainingDto training, string side) =>
        SavedSettings.GetBrain(training, side) is { } brain ? $"{brain.Brain} {brain.ModelId}" : "";

    /// <summary>Completed, and nothing was skipped. That the last stages were below the threshold changes nothing.</summary>
    private static bool IsFull(ExperimentVariantDto variant) =>
        variant.Training.State == TrainingStates.Completed && variant.Training.Stages.All(TrainingTexts.IsFinished);

    private static int CountFinished(ExperimentVariantDto variant) => variant.Training.Stages.Count(TrainingTexts.IsFinished);

    private static TrainingStageDto? GetLastFinished(ExperimentVariantDto variant) =>
        variant.Training.Stages.LastOrDefault(TrainingTexts.IsFinished);

    private void Sort()
    {
        var column = Columns.First(item => item.Key == sortKey);
        var (values, stages) = (new ValueComparer(column.IsLargestFirst != isReversed), new ValueComparer(!isReversed));

        // Equal ones stay in the order of the variants, because the sorting is stable.
        Rows =
        [
            .. Rows.OrderBy(row => row.Variant)
                .GroupBy(row => column.GetValue(row) is not null
                    && (!column.IsResult || row.Training.State == TrainingStates.Completed))
                .OrderByDescending(group => group.Key)
                .SelectMany(group => !group.Key ? group
                    : column.IsResult
                        ? group.OrderBy(CountFinished, stages).ThenBy(column.GetValue, values)
                        : group.OrderBy(column.GetValue, values).AsEnumerable()),
        ];
    }

    private static List<ExperimentColumn> GetColumns(ExperimentDto experiment)
    {
        var sides = experiment.Variants[0].Training.Sides.Select(side => side.Side).ToList();
        var columns = new List<ExperimentColumn>
        {
            new(VariantKey, "Variant", row => row.Variant, row => $"{row.Variant}"),
        };
        columns.AddRange(experiment.VaryingSettings.Select(setting => GetColumn(setting, sides)));
        columns.Add(new(StateKey, "State", row => GetPlace(row.Training.State), row => ExperimentTexts.GetState(row.Training)));
        if (sides.Contains(ActorSides.Hero))
        {
            columns.Add(GetSuccess(FoundExitsKey, "Success, found exits", stage => stage.FoundExitRate));
        }

        if (sides.Contains(ActorSides.Enemy))
        {
            columns.Add(GetSuccess(CatchesKey, "Success, catches", stage => stage.CaughtRate));
        }

        columns.Add(new(
            StepsKey,
            "Steps to the exit",
            row => GetLastFinished(row)?.AverageWonSteps,
            row => GetLastFinished(row)?.AverageWonSteps is { } steps ? Format.OneDecimal(steps) : Format.None)
        {
            IsResult = true,
            IsNumber = true,
            Help = new SettingText(
                "Steps to the exit", "The average steps of the hero in those of the same episodes in which it has reached the exit."),
        });
        columns.Add(new(StagesKey, "Stages", row => CountFinished(row), row => ExperimentTexts.GetStages(row.Training))
        {
            IsLargestFirst = true,
        });
        columns.Add(new(
            RunningTimeKey, "Running time", row => row.Training.RunningSeconds, row => Format.Duration(row.Training.RunningSeconds))
        {
            IsNumber = true,
        });
        return columns;
    }

    private static ExperimentColumn GetSuccess(string key, string label, Func<TrainingStageDto, double?> getShare) => new(
        key,
        label,
        row => GetLastFinished(row) is { } stage ? getShare(stage) : null,
        row => TrainingTexts.GetShare(GetLastFinished(row) is { } stage ? getShare(stage) : null))
    {
        IsLargestFirst = true,
        IsResult = true,
        HasBest = true,
        IsNumber = true,
        Help = new SettingText(label, Success),
    };

    private static ExperimentColumn GetColumn(string setting, IReadOnlyList<string> sides)
    {
        var brainOf = setting switch
        {
            VaryingSettings.ActorBrain => ActorSides.Hero,
            VaryingSettings.EnemyBrain => ActorSides.Enemy,
            _ => null,
        };
        return new ExperimentColumn(
            setting,
            setting == VaryingSettings.ThresholdPercent ? TrainingTexts.GetThresholdLabel(sides) : SettingTexts.GetVaryingLabel(setting),
            row => brainOf is null ? SavedSettings.GetNumber(row.Training, setting) : SavedSettings.GetText(row.Training, setting),
            row => SavedSettings.GetText(row.Training, setting))
        {
            IsNumber = brainOf is null,
            Help = SettingTexts.FindVarying(setting),
            GetNote = row => brainOf is not null
                && SavedSettings.GetBrain(row.Training, brainOf) is { ModelId: not null, VisionRadius: var radius }
                    ? $"Vision radius: {SeriesTexts.GetVision(radius)}"
                    : null,
        };
    }

    /// <summary>In the order in which a training goes through them.</summary>
    private static int GetPlace(string state) => state switch
    {
        TrainingStates.Queued => 0,
        TrainingStates.Running => 1,
        TrainingStates.Completed => 2,
        _ => 3,
    };

    private sealed class ValueComparer(bool isDescending) : IComparer<IComparable?>, IComparer<int>
    {
        public int Compare(IComparable? x, IComparable? y)
        {
            var order = (x, y) is (string one, string other)
                ? string.Compare(one, other, StringComparison.OrdinalIgnoreCase)
                : Comparer<IComparable>.Default.Compare(x, y);
            return isDescending ? -order : order;
        }

        public int Compare(int x, int y) => isDescending ? y.CompareTo(x) : x.CompareTo(y);
    }
}
