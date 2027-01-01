using System.Globalization;
using AiSandBox.Api.Dtos;
using AiSandBox.SharedKernel;
using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Host.Series;

/// <summary>
/// Recordings and maps between the DTOs of the API and the contracts of Simulation. Inside of both the names are in lower
/// case.
/// </summary>
internal static class RecordingMapping
{
    /// <summary>The DTO must be valid. What it omits keeps the default of the contracts.</summary>
    public static RecordingSettings ToSettings(this RecordingSettingsDto dto)
    {
        var defaults = new RecordingSettings();
        return new RecordingSettings
        {
            Outcome = dto.Outcome is null ? null : Enum.Parse<EpisodeOutcome>(dto.Outcome, ignoreCase: true),
            StepsFrom = dto.StepsFrom,
            StepsTo = dto.StepsTo,
            PathFrom = dto.PathFrom,
            PathTo = dto.PathTo,
            Maximum = dto.Maximum ?? defaults.Maximum,
            WithProbabilities = dto.WithProbabilities ?? defaults.WithProbabilities,
        };
    }

    public static RecordingSettingsDto ToDto(this RecordingSettings settings) => new()
    {
        Outcome = settings.Outcome?.ToString(),
        StepsFrom = settings.StepsFrom,
        StepsTo = settings.StepsTo,
        PathFrom = settings.PathFrom is { } from ? WithoutZerosAtTheEnd(from) : null,
        PathTo = settings.PathTo is { } to ? WithoutZerosAtTheEnd(to) : null,
        Maximum = settings.Maximum,
        WithProbabilities = settings.WithProbabilities,
    };

    /// <summary>The DTO must be valid.</summary>
    public static WorldState ToState(this MapDto dto) => new(
        dto.Width!.Value,
        dto.Height!.Value,
        [
            .. dto.Objects!.Select(item => new GridObjectState(
                Enum.Parse<GridObjectKind>(item!.Kind!, ignoreCase: true),
                item.Id!.Value,
                new Position(item.X!.Value, item.Y!.Value))),
        ]);

    public static RecordingListDto ToDto(this RecordingList list) => new()
    {
        Items = [.. list.Items.Select(ToDto)],
        Total = list.Total,
        Maximum = list.Maximum,
        Matching = list.Matching,
    };

    public static RecordingDto ToDto(this Recording recording) => new(
        recording.Summary.ToDto(),
        new RecordingBodyDto(recording.InitialState.ToDto(), [.. recording.Steps.Select(ToDto)]));

    private static RecordingSummaryDto ToDto(this RecordingSummary summary) => new()
    {
        Episode = summary.Episode,
        Outcome = summary.Outcome.ToString(),
        CaughtBy = summary.CaughtBy,
        Turns = summary.Turns,
        Steps = summary.Steps,
        AllSteps = summary.AllSteps,
        BlockedSteps = summary.BlockedSteps,
        ShortestPath = summary.ShortestPath,
        Seed = summary.Seed,
        Saved = summary.Saved,
    };

    private static MapDto ToDto(this WorldState state) => new()
    {
        Width = state.Width,
        Height = state.Height,
        Objects = state.Objects.ToDto(),
    };

    public static MapObjectDto[] ToDto(this IReadOnlyList<GridObjectState> objects) =>
    [
        .. objects.Select(item => new MapObjectDto
        {
            Id = item.Id,
            Kind = ToLowerCase(item.Kind),
            X = item.Position.X,
            Y = item.Position.Y,
        }),
    ];

    private static RecordedStepDto ToDto(EpisodeStep step) => new(
        step.Number,
        step.Turn,
        step.ActorId.Value,
        ToName(step.Action),
        ToLowerCase(step.Result),
        [.. step.Changes.Select(change => new ObjectChangeDto(change.ObjectId, change.Position.X, change.Position.Y))],
        step.Probabilities?.ToArray());

    /// <summary>The name of an action in the API.</summary>
    public static string ToName(ActorAction action) => action switch
    {
        ActorAction.Up => "up",
        ActorAction.Down => "down",
        ActorAction.Left => "left",
        ActorAction.Right => "right",
        ActorAction.Stay => "stay",
        ActorAction.UpLeft => "up-left",
        ActorAction.UpRight => "up-right",
        ActorAction.DownLeft => "down-left",
        ActorAction.DownRight => "down-right",
        _ => throw new ArgumentOutOfRangeException(nameof(action), action, "The action has no name."),
    };

    public static string ToLowerCase<T>(T value)
        where T : struct, Enum => value.ToString().ToLowerInvariant();

    /// <summary>
    /// The database gives back 1.5 as 1.50, and JSON would show it. No value has more than 4 decimals, so none is rounded.
    /// </summary>
    public static decimal WithoutZerosAtTheEnd(decimal value) =>
        decimal.Parse(value.ToString("0.####", CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
}
