using AiSandBox.Api.Dtos;
using AiSandBox.SharedKernel;
using AiSandBox.UI.Web.Api;
using AiSandBox.UI.Web.Features.EpisodeForms;
using AiSandBox.UI.Web.Shell;

namespace AiSandBox.UI.Web.Features.Series;

/// <summary>The values of a <see cref="SeriesDto"/> in words.</summary>
internal static class SeriesTexts
{
    /// <summary>For figures of series with enemies.</summary>
    public const string OnlyHeroCounts = "All steps and turns are those of the hero, not those of the enemies.";

    /// <summary>For a copied seed.</summary>
    public const string EqualSeed = "An equal seed with equal map settings gives equal maps";

    /// <summary>The vision radius that has no limit.</summary>
    public const int WholeMap = -1;

    /// <summary>Everything that was given at the start, except the number of episodes.</summary>
    public static IReadOnlyList<(string Label, string Value)> GetSettings(SeriesDto series) =>
    [
        ("Map", $"{series.Width} x {series.Height}"),
        ("Block share", series.BlockSharePercent is { } share ? $"{share}%" : Format.None),
        ("Map source", GetMapSource(series.MapSource)),
        ("Maximum turns", Format.Count(series.MaxTurns)),
        (SettingTexts.HeroSpeed.Label, $"{series.ActorSpeed} steps per turn"),
        ("Vision radius", GetVision(series.VisionRadius)),
        ("Brain", GetBrain(series)),
        ("Enemies", GetEnemies(series.Enemies)),
        ("Seed", series.Seed.ToString(Format.Culture)),
        ("Threads", series.Threads?.ToString(Format.Culture) ?? "as in appsettings.json"),
        ("Recording", GetRecording(series.Recording, series.Enemies.Count > 0)),
    ];

    public static string GetBrain(SeriesDto series) => GetBrain(series.Brain, series.ModelName, series.ModelDeleted);

    public static string GetBrain(EnemiesDto enemies) =>
        GetBrain(enemies.Brain ?? "", enemies.ModelName, enemies.ModelDeleted);

    /// <summary>A brain, or the name of a trained model: <c>PPO 30x30 b20 r5 #3 (deleted)</c></summary>
    public static string GetBrain(string brain, string? modelName, bool isModelDeleted) =>
        isModelDeleted ? $"{modelName ?? NameTexts.GetBrain(brain)} (deleted)" : modelName ?? NameTexts.GetBrain(brain);

    /// <summary>The brains of both sides: <c>Go right against 3 x Chaser</c>, without enemies only that of the hero.</summary>
    public static string GetBrains(SeriesDto series) => series.Enemies.Count > 0
        ? $"{GetBrain(series)} against {series.Enemies.Count} x {GetBrain(series.Enemies)}"
        : GetBrain(series);

    /// <summary>
    /// <c>3 enemies: distance at least 5, speed 2, vision 5 cells, Chaser</c>, or <c>3% of cells (27 enemies): ...</c> when they are
    /// set in another way. Without the number in a training, where every stage has its own. Those of a ready map have no distance,
    /// and those that learn no brain.
    /// </summary>
    public static string GetEnemies(EnemiesDto enemies)
    {
        var amount = EnemyAmounts.Get(enemies);
        if (enemies.Count == 0 || amount is { Value: 0 })
        {
            return "none";
        }

        var distance = enemies.Distance is { } cells ? $"distance at least {cells}, " : "";
        var number = enemies.Count is { } count ? EnemyAmounts.GetText(count) : null;
        var setting = amount is null or { Way: EnemyWay.FixedNumber } ? number
            : $"{EnemyAmounts.GetText(amount)}{(number is null ? "" : $" ({number})")}";
        return $"{setting}: {distance}speed {enemies.Speed}, "
            + $"vision {GetVision(enemies.VisionRadius)}{(enemies.Brain is null ? "" : $", {GetBrain(enemies)}")}";
    }

    /// <summary>A vision radius: 5 cells, own cell only, whole map.</summary>
    public static string GetVision(int radius) => radius switch
    {
        WholeMap => "whole map",
        0 => "own cell only",
        1 => "1 cell",
        _ => $"{Format.Count(radius)} cells",
    };

    /// <summary>The limits of a vision radius: -1 to 100, -1: the whole map.</summary>
    public static string GetHintOfVision(LimitsDto limits) =>
        limits.Min <= WholeMap ? $"{LimitTexts.GetHint(limits)}, {WholeMap}: the whole map" : LimitTexts.GetHint(limits);

    public static string GetFailureReason(string reason) => reason switch
    {
        "FailedEpisodesLimitReached" => "Too many episodes failed.",
        "NoValidResult" => "No episode has a valid result.",
        "WorkerFault" => "The worker of Host failed. The details are in the log of Host.",
        "ReadyMapUnreadable" => "The saved map of the series cannot be read.",
        "ModelUnreadable" => "The trained model of the series cannot be loaded.",
        _ => "The reason is unknown.",
    };

    /// <param name="outcome">One of <see cref="EpisodeOutcomes"/>.</param>
    /// <param name="caughtBy">The number of the enemy, for a single episode.</param>
    public static string GetOutcome(string outcome, int? caughtBy = null) => outcome switch
    {
        EpisodeOutcomes.Caught => caughtBy is { } enemy ? $"caught by enemy {enemy}" : "caught",
        EpisodeOutcomes.ExitReached => "exit reached",
        EpisodeOutcomes.TurnLimitReached => "turn limit reached",
        _ => outcome,
    };

    public static string GetMapSource(MapSourceDto source) => source.Kind switch
    {
        MapSourceDto.Generated => "Generated",
        MapSourceDto.Recording =>
            $"Series {source.SeriesId}, episode {source.Episode}, step {source.Step} of its recording",
        MapSourceDto.Json => "Given as JSON",
        _ => source.Kind,
    };

    /// <summary>Why no new series can be started like this one. Null: it can.</summary>
    public static string? GetReasonNotToRepeat(SeriesDto series) => series.MapSource.Kind == MapSourceDto.Generated
        ? null
        : "A series on a ready map cannot be started here yet.";

    /// <summary>All conditions in one line.</summary>
    public static string GetRecording(RecordingSettingsDto? recording, bool hasEnemies = false)
    {
        if (recording is null)
        {
            return "No recording";
        }

        string?[] parts =
        [
            recording.Outcome is { } outcome ? GetOutcome(outcome) : "any outcome",
            GetRange(hasEnemies ? "steps of the hero" : "steps", Show(recording.StepsFrom), Show(recording.StepsTo)),
            GetRange("path compared with the shortest", Show(recording.PathFrom), Show(recording.PathTo)),
            recording.Maximum is { } maximum ? $"at most {Format.Count(maximum)} recordings" : null,
            recording.WithProbabilities == true ? "with move probabilities" : null,
        ];
        return string.Join(", ", parts.OfType<string>());
    }

    private static string? GetRange(string what, string? from, string? to) => (from, to) switch
    {
        (null, null) => null,
        (_, null) => $"{what} from {from}",
        (null, _) => $"{what} up to {to}",
        _ => $"{what} {from} to {to}",
    };

    private static string? Show(int? value) => value is { } number ? Format.Count(number) : null;

    private static string? Show(decimal? value) => value?.ToString("0.##", Format.Culture);
}
