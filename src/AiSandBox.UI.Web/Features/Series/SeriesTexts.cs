using AiSandBox.Api.Dtos;
using AiSandBox.UI.Web.Api;
using AiSandBox.UI.Web.Shell;

namespace AiSandBox.UI.Web.Features.Series;

/// <summary>The values of a <see cref="SeriesDto"/> in words.</summary>
internal static class SeriesTexts
{
    /// <summary>Everything that was given at the start, except the number of episodes.</summary>
    public static IReadOnlyList<(string Label, string Value)> GetSettings(SeriesDto series) =>
    [
        ("Map", $"{series.Width} x {series.Height}"),
        ("Block share", series.BlockSharePercent is { } share ? $"{share}%" : Format.None),
        ("Map source", GetMapSource(series.MapSource)),
        ("Maximum turns", Format.Count(series.MaxTurns)),
        ("Actor speed", $"{series.ActorSpeed} steps per turn"),
        ("Vision radius", GetVision(series.VisionRadius)),
        ("Brain", GetBrain(series)),
        ("Seed", series.Seed.ToString(Format.Culture)),
        ("Threads", series.Threads?.ToString(Format.Culture) ?? "as in appsettings.json"),
        ("Recording", GetRecording(series.Recording)),
    ];

    public static string GetBrain(SeriesDto series) => GetBrain(series.Brain, series.ModelName, series.ModelDeleted);

    /// <summary>A brain, or the name of a trained model: <c>PPO 30x30 b20 r5 #3 (deleted)</c></summary>
    public static string GetBrain(string brain, string? modelName, bool isModelDeleted) =>
        isModelDeleted ? $"{modelName ?? brain} (deleted)" : modelName ?? brain;

    /// <summary>A vision radius: 5 cells, own cell only, whole map.</summary>
    public static string GetVision(int radius) => radius switch
    {
        -1 => "whole map",
        0 => "own cell only",
        1 => "1 cell",
        _ => $"{Format.Count(radius)} cells",
    };

    public static string GetFailureReason(string reason) => reason switch
    {
        "FailedEpisodesLimitReached" => "Too many episodes failed.",
        "NoValidResult" => "No episode has a valid result.",
        "WorkerFault" => "The worker of Host failed. The details are in the log of Host.",
        "ReadyMapUnreadable" => "The saved map of the series cannot be read.",
        "ModelUnreadable" => "The trained model of the series cannot be loaded.",
        _ => "The reason is unknown.",
    };

    public static string GetOutcome(string outcome) => outcome switch
    {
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

    /// <summary>All conditions in one line.</summary>
    public static string GetRecording(RecordingSettingsDto? recording)
    {
        if (recording is null)
        {
            return "No recording";
        }

        string?[] parts =
        [
            recording.Outcome is { } outcome ? GetOutcome(outcome) : "any outcome",
            GetRange("steps", Show(recording.StepsFrom), Show(recording.StepsTo)),
            GetRange("path compared with the shortest", Show(recording.PathFrom), Show(recording.PathTo)),
            recording.Maximum is { } maximum ? $"at most {Format.Count(maximum)} recordings" : null,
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
