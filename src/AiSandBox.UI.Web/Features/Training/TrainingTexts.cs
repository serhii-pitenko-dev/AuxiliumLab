using AiSandBox.Api.Dtos;
using AiSandBox.UI.Web.Api;
using AiSandBox.UI.Web.Features.EpisodeForms;
using AiSandBox.UI.Web.Features.Series;
using AiSandBox.UI.Web.Features.Statistics;
using AiSandBox.UI.Web.Features.Training.Start;
using AiSandBox.UI.Web.Shell;

namespace AiSandBox.UI.Web.Features.Training;

/// <summary>The values of a <see cref="TrainingDto"/> in words.</summary>
internal static class TrainingTexts
{
    private static readonly (string Label, string Value)[] NoLines = [];

    /// <summary>Under the stages, before and after the start.</summary>
    public const string EpisodesRemark =
        "The number of episodes is a minimum: the last rollout is played to its end.";

    /// <summary>The same on the page of a training with enemies: there a stage does not wait for a rollout.</summary>
    public const string EpisodesRemarkWithEnemies =
        "A stage ends as soon as it has its number of episodes. Episodes that end at the same moment count too.";

    /// <summary>The head of the column with <see cref="GetFewerEnemies"/>.</summary>
    public static readonly SettingText FewerEnemies = new(
        "Fewer enemies",
        "In how many of all ended games of the stage the map had fewer enemies than set, because its walls left no room for more.");

    /// <summary>50x10</summary>
    public static string GetSize(int? width, int? height) => $"{width}x{height}";

    /// <summary>2. 50x10: a training can have the same size twice.</summary>
    public static string GetStage(TrainingStageDto stage) =>
        $"{stage.Number}. {GetSize(stage.Width, stage.Height)}";

    /// <summary>For the form of a new training with enemies.</summary>
    public static string GetRolloutRemark(RolloutRulesDto rules) =>
        $"{EpisodesRemarkWithEnemies} A side learns when it has at least {Format.Count(rules.DecisionsWithEnemies)} decisions, "
        + "those of all enemies together.";

    /// <param name="sides">Those that learn. A threshold is there only when it is one.</param>
    public static string GetThresholdLabel(IReadOnlyList<string> sides) => $"{SettingTexts.ThresholdLabel} of {GetWins(sides)}";

    /// <summary>What the success of a side is measured by: <c>found exits</c> or <c>catches</c>.</summary>
    private static string GetWins(IReadOnlyList<string> sides) => sides is [ActorSides.Enemy] ? "catches" : "found exits";

    /// <summary>
    /// The success of the side that learns: <c>99.8%</c>, of the enemies <c>31.5% catches</c>, of both
    /// <c>59.0% exits, 31.5% catches</c>.
    /// </summary>
    public static string GetSuccess(TrainingSummaryDto training)
    {
        var catches = training.CurrentStage?.CaughtRate is { } caught ? $"{Format.Percent(caught)} catches" : Format.None;
        return training.Sides switch
        {
            [ActorSides.Enemy] => catches,
            [_, _] when training.CurrentStage?.FoundExitRate is { } found => $"{Format.Percent(found)} exits, {catches}",
            _ => GetShare(training.CurrentStage?.FoundExitRate),
        };
    }

    /// <summary>99.8%</summary>
    public static string GetShare(double? share) => share is { } value ? Format.Percent(value) : Format.None;

    /// <summary>A figure of <see cref="CollisionTexts"/> over the latest episodes of a stage, like the found exits.</summary>
    /// <param name="name">Of the figure.</param>
    public static FigureText GetCollisions(TrainingStageDto stage, string name)
    {
        const string suffix = " in the latest episodes";
        if (stage.Episodes == 0)
        {
            return new FigureText(Format.None, "no ended episodes yet");
        }

        if (name == CollisionTexts.BlockedSteps)
        {
            return CollisionTexts.GetBlockedSteps(stage.BlockedSteps, "no steps", suffix);
        }

        if (!stage.WithEnemies)
        {
            return new FigureText(Format.None, CollisionTexts.NoEnemies);
        }

        return name == CollisionTexts.WalkedIntoEnemy
            ? CollisionTexts.GetWalkedIntoEnemy(stage.WalkedIntoEnemy, CollisionTexts.NoCaughtEpisode + suffix, suffix)
            : CollisionTexts.GetEnemiesInEachOthersWay(
                stage.EnemiesInEachOthersWay, CollisionTexts.NoEnemySteps + suffix, suffix);
    }

    /// <summary>The number of enemies on the maps of a stage: <c>9</c>, or <c>10 (typed)</c> when it does not follow the setting.</summary>
    public static string GetEnemyCount(TrainingStageDto stage) =>
        $"{Format.Count(stage.EnemyCount)}{(stage.IsEnemyCountTyped ? " (typed)" : "")}";

    /// <summary><c>12 of 4,000 games</c>: all ended ones of the stage, not only the latest. No data is never 0.</summary>
    public static FigureText GetFewerEnemies(TrainingStageDto stage) => stage switch
    {
        { WithEnemies: false } => new FigureText(Format.None, CollisionTexts.NoEnemies),
        { Episodes: 0 } => new FigureText("no games yet"),
        { GamesWithFewerEnemies: { } games } =>
            new FigureText($"{Format.Count(games)} of {Format.Count(stage.Episodes)} {(stage.Episodes == 1 ? "game" : "games")}"),
        _ => new FigureText(Format.None, CollisionTexts.NotRecorded),
    };

    /// <summary><c>10,412 / 10,000</c></summary>
    public static string GetEpisodes(TrainingStageDto stage) =>
        $"{Format.Count(stage.Episodes)} / {Format.Count(stage.EpisodesToPlay)}";

    /// <summary>For the bar: full at the number of the settings, also when more episodes have ended.</summary>
    public static double GetDonePercent(TrainingStageDto stage) =>
        Math.Min(100, 100.0 * stage.Episodes / stage.EpisodesToPlay);

    /// <summary>The API leaves the stage in which a training has failed as running.</summary>
    public static string GetStageState(TrainingDto training, TrainingStageDto stage) => stage.State switch
    {
        TrainingStageStates.Waiting => "waiting",
        TrainingStageStates.Running => training.State == TrainingStates.Failed ? "failed" : "running",
        TrainingStageStates.Reached => "reached",
        TrainingStageStates.NotReached => "not reached",
        TrainingStageStates.Finished => "finished",
        _ => stage.State,
    };

    /// <summary>The stage was played to its end, whatever its success.</summary>
    public static bool IsFinished(TrainingStageDto stage) =>
        stage.State is TrainingStageStates.Reached or TrainingStageStates.NotReached or TrainingStageStates.Finished;

    /// <summary>The last finished stage in their order, when at least one side has a model to play it. Null: nothing to run.</summary>
    public static TrainingStageDto? GetStageToRun(TrainingDto training) =>
        training.Sides.Any(side => side.HasUsableModel) ? training.Stages.LastOrDefault(IsFinished) : null;

    /// <summary>Why an ended training with a finished stage has no model to run. Null: it has one, or its state says enough.</summary>
    public static string? GetReasonNotToRun(TrainingDto training) =>
        training.State is TrainingStates.Completed or TrainingStates.Failed
            && training.Stages.Any(IsFinished) && !training.Sides.Any(side => side.HasUsableModel)
            ? "It cannot be run: its stages ended without any learning, so it has no model."
            : null;

    /// <summary>The stage that is played now, null when nothing learns.</summary>
    public static TrainingStageDto? GetCurrentStage(TrainingDto training) =>
        training.State == TrainingStates.Running
            ? training.Stages.FirstOrDefault(stage => stage.State == TrainingStageStates.Running)
            : null;

    /// <summary>What happens with the training now, or how it ended.</summary>
    public static string GetSummary(TrainingDto training) => training.State switch
    {
        TrainingStates.Queued => "Queued.",
        TrainingStates.Running => GetCurrentStage(training) is { } stage
            ? $"Running: {(training.Sides.Count > 1 ? "the models of both sides learn" : "the model learns")} in stage "
                + $"{GetStage(stage)} now. The training has {training.Stages.Count} stages."
            : "Running: the next stage is about to start.",
        TrainingStates.Completed when training.ThresholdNotReached =>
            "Completed early, threshold not reached: two stages one after another have fewer than "
            + $"{training.ThresholdPercent}% {GetWins(GetSides(training))}.",
        TrainingStates.Completed => "Completed: all stages are done.",
        TrainingStates.Failed => "Failed.",
        _ => training.State,
    };

    /// <param name="code">Of a <see cref="TrainingFailureDto"/>.</param>
    public static string GetFailure(string code) => code switch
    {
        "TrainerNotAvailable" =>
            "The trainer could not be reached, or was not free within 1 minute, when it was the turn of the training.",
        "TrainerFailed" => "The trainer reported an error, was gone or silent, or sent a model that cannot be used.",
        "Interrupted" => "Host or the database went down while the training ran.",
        "EngineFailed" => "Host failed while it played or saved. The details are in the log of Host.",
        _ => "The reason is unknown.",
    };

    public static IReadOnlyList<(string Label, string Value)> GetFailureLines(TrainingDto training, TimeZoneInfo zone)
    {
        if (training.Failure is not { } failure)
        {
            return [];
        }

        var stage = training.Stages.FirstOrDefault(item => item.Number == failure.Stage);
        return
        [
            ("Code", failure.Code),
            ("Time", Format.LocalTime(failure.Time, zone)),
            ("Stage", stage is null ? "before the first one" : GetStage(stage)),
            ("Saved episodes of the stage", failure.Episodes is { } episodes ? Format.Count(episodes) : Format.None),
        ];
    }

    /// <summary>Everything that was given at the start, except the stages, and the times.</summary>
    public static IReadOnlyList<(string Label, string Value)> GetSettings(TrainingDto training, TimeZoneInfo zone) =>
    [
        ("Id", training.Id.ToString(Format.Culture)),
        (SettingTexts.Learns.Label, NameTexts.GetMode(training.Learns)),
        .. training.LearningsPerPhase is { } perPhase
            ? [("Learnings per phase", $"{Format.Count(perPhase)}, the hero begins")]
            : NoLines,
        .. training.Sides.Select(side => (
            side.Side == ActorSides.Hero ? "Learnings of the hero" : "Learnings of the enemies",
            side.Learnings is { } learnings ? Format.Count(learnings) : Format.None)),
        .. training.Sides.Any(side => side.SeesEnemies) ? NoLines : [("Model", ModelList.SeesNoEnemies)],
        ("Block share", $"{training.BlockSharePercent}%"),
        (SettingTexts.HeroSpeed.Label, $"{training.ActorSpeed} steps per turn"),
        ("Vision radius", SeriesTexts.GetVision(training.VisionRadius)),
        .. training.Brain is { } brain
            ? [("Brain of the hero", SeriesTexts.GetBrain(brain, training.ModelName, training.ModelDeleted))]
            : NoLines,
        ("Enemies", SeriesTexts.GetEnemies(training.Enemies)),
        .. GetReward("Reward for the exit", training.ExitReward),
        .. GetReward("Penalty for being caught", training.CaughtPenalty),
        .. GetReward("Penalty for an episode without the exit", training.Penalty),
        .. GetReward("Penalty for each hit into a wall", training.WallPenalty),
        .. GetReward("Reward of every enemy for a catch", training.EnemyRewards?.CatchReward),
        .. GetReward("Bonus of the enemy that catches", training.EnemyRewards?.CatchBonus),
        .. GetReward("Penalty of an enemy when the hero reaches the exit", training.EnemyRewards?.ExitPenalty),
        .. GetReward("Penalty of an enemy for an episode without a catch", training.EnemyRewards?.Penalty),
        .. GetReward("Penalty of an enemy for each hit into a wall", training.EnemyRewards?.WallPenalty),
        .. training.ThresholdPercent is { } threshold
            ? [("Threshold", $"{threshold}% of {GetWins(GetSides(training))}")]
            : NoLines,
        ("Seed", training.Seed.ToString(Format.Culture)),
        ("Created", Format.LocalTime(training.Created, zone)),
        ("Started", GetTime(training.Started, zone)),
        ("Ended", GetTime(training.Ended, zone)),
        ("Running time", Format.Duration(training.RunningSeconds)),
        (EpisodeTimeTexts.Average.Label, EpisodeTimeTexts.Get(training.SecondsPerEpisode)),
    ];

    /// <summary>What the trainer has reported, by name. Empty before the first stage.</summary>
    public static IReadOnlyList<(string Label, string Value)> GetReported(IReadOnlyDictionary<string, string>? values) =>
        values is null
            ? []
            : [.. values.OrderBy(value => value.Key, StringComparer.Ordinal).Select(value => (value.Key, value.Value))];

    private static string[] GetSides(TrainingDto training) => [.. training.Sides.Select(side => side.Side)];

    /// <summary>at worst -15 per episode (1,000 turns x speed 3)</summary>
    /// <param name="price">For one hit into a wall.</param>
    /// <param name="turns">The most in an episode.</param>
    /// <param name="speed">Steps of the actor in a turn. Each of them can be a hit.</param>
    public static string GetHighestWallCost(decimal price, int turns, int speed) =>
        $"at worst {ShowCost(price * turns * speed)} per episode "
        + $"({Format.Count(turns)} {(turns == 1 ? "turn" : "turns")} x speed {speed})";

    /// <summary>The same for several trainings whose costs, turns or speeds differ: <c>at worst -0.5 to -1 per episode</c>.</summary>
    public static string GetHighestWallCost(ValueRange<decimal> costs) => $"at worst {costs.ToText(ShowCost)} per episode";

    private static string ShowCost(decimal cost) => cost.ToString("#,0.####", Format.Culture);

    /// <summary>No line when the reward has no meaning in this training. The price of a hit into a wall has up to 4 decimals.</summary>
    private static (string Label, string Value)[] GetReward(string label, decimal? reward) =>
        reward is { } value ? [(label, value.ToString("0.####", Format.Culture))] : NoLines;

    private static string GetTime(DateTimeOffset? time, TimeZoneInfo zone) =>
        time is { } value ? Format.LocalTime(value, zone) : Format.None;
}
