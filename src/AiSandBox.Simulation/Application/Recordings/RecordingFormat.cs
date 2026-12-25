using System.Text.Json;
using System.Text.Json.Serialization;
using AiSandBox.SharedKernel;
using AiSandBox.Simulation.Contracts;
using AiSandBox.Simulation.Domain;

namespace AiSandBox.Simulation.Application.Recordings;

/// <summary>
/// The one place that knows the saved JSON of recordings and ready maps. Writes the current version and reads all versions
/// there ever were. Whoever changes the JSON raises the version and keeps the reading of the earlier ones. Everything that
/// cannot be read is a <see cref="RecordingUnreadableException"/>.
/// </summary>
/// <remarks>
/// The JSON has its own types and texts: a renamed member of <c>Contracts/</c> must not change what is saved.
/// </remarks>
internal static class RecordingFormat
{
    public const int RecordingVersion = 3;
    public const int ReadyMapVersion = 2;

    /// <summary>A missing field, null and a wrong type are errors, not defaults.</summary>
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
    };

    private static readonly (GridObjectKind Value, string Text)[] FirstKinds =
    [
        (GridObjectKind.Actor, "actor"),
        (GridObjectKind.Exit, "exit"),
        (GridObjectKind.Block, "block"),
    ];

    /// <summary>Of the recordings up to version 2 and the ready maps of version 1.</summary>
    private static readonly SavedNames<GridObjectKind> KindsBeforeEnemies = new(FirstKinds);

    /// <summary>Recordings of version 3 and ready maps of version 2 differ from the version before only in the enemies.</summary>
    private static readonly SavedNames<GridObjectKind> Kinds = new([.. FirstKinds, (GridObjectKind.Enemy, "enemy")]);

    private static readonly (ActorAction Value, string Text)[] FirstActions =
    [
        (ActorAction.Up, "up"),
        (ActorAction.Down, "down"),
        (ActorAction.Left, "left"),
        (ActorAction.Right, "right"),
        (ActorAction.Stay, "stay"),
    ];

    private static readonly SavedNames<ActorAction> ActionsOfVersion1 = new(FirstActions);

    /// <summary>Version 2 differs from version 1 only in the diagonal moves.</summary>
    private static readonly SavedNames<ActorAction> Actions = new(
    [
        .. FirstActions,
        (ActorAction.UpLeft, "up-left"),
        (ActorAction.UpRight, "up-right"),
        (ActorAction.DownLeft, "down-left"),
        (ActorAction.DownRight, "down-right"),
    ]);

    private static readonly SavedNames<StepResult> Results = new(
        (StepResult.Moved, "moved"),
        (StepResult.Blocked, "blocked"),
        (StepResult.Stayed, "stayed"));

    /// <summary>JSON in UTF-8 of <see cref="RecordingVersion"/>.</summary>
    public static byte[] WriteRecording(WorldState initialState, IReadOnlyList<EpisodeStep> steps) =>
        JsonSerializer.SerializeToUtf8Bytes(new RecordingJson(ToJson(initialState), [.. steps.Select(ToJson)]), Options);

    /// <summary>JSON in UTF-8 of <see cref="ReadyMapVersion"/>.</summary>
    public static byte[] WriteReadyMap(WorldState state) => JsonSerializer.SerializeToUtf8Bytes(ToJson(state), Options);

    /// <exception cref="RecordingUnreadableException">The version is unknown or the body is damaged.</exception>
    public static RecordedEpisode ReadRecording(int version, byte[] body)
    {
        var (kinds, actions) = version switch
        {
            1 => (KindsBeforeEnemies, ActionsOfVersion1),
            2 => (KindsBeforeEnemies, Actions),
            RecordingVersion => (Kinds, Actions),
            _ => throw UnknownVersion(version),
        };
        var recording = Parse<RecordingJson>(body);
        return new RecordedEpisode(
            ToState(recording.InitialState, kinds), [.. recording.Steps.Select(step => ToStep(step, actions))]);
    }

    /// <summary>Returns a state that an episode can start from.</summary>
    /// <exception cref="RecordingUnreadableException">The version is unknown or the body is damaged.</exception>
    public static WorldState ReadReadyMap(int version, byte[] body)
    {
        var kinds = version switch
        {
            1 => KindsBeforeEnemies,
            ReadyMapVersion => Kinds,
            _ => throw UnknownVersion(version),
        };
        var state = ToState(Parse<StateJson>(body), kinds);
        try
        {
            // Only valid maps are saved. Without the check every episode would fail for a damaged one.
            return ReadyMap.Create(state, from: null).State;
        }
        catch (InvalidEpisodeSetupException invalid)
        {
            throw new RecordingUnreadableException("the ready map is not valid", invalid);
        }
    }

    private static RecordingUnreadableException UnknownVersion(int version) =>
        new($"the format version {version} is unknown");

    private static T Parse<T>(byte[] body)
        where T : class
    {
        try
        {
            return JsonSerializer.Deserialize<T>(body, Options)
                ?? throw new RecordingUnreadableException("the JSON is null");
        }
        catch (JsonException wrong)
        {
            throw new RecordingUnreadableException("the JSON does not have the expected form", wrong);
        }
    }

    private static StateJson ToJson(WorldState state) => new(
        state.Width,
        state.Height,
        [.. state.Objects.Select(item => new ObjectJson(item.Id, Kinds.ToText(item.Kind), item.Position.X, item.Position.Y))]);

    private static StepJson ToJson(EpisodeStep step) => new(
        step.Number,
        step.Turn,
        step.ActorId.Value,
        Actions.ToText(step.Action),
        Results.ToText(step.Result),
        [.. step.Changes.Select(change => new ChangeJson(change.ObjectId, change.Position.X, change.Position.Y))]);

    private static WorldState ToState(StateJson state, SavedNames<GridObjectKind> kinds) => new(
        state.Width,
        state.Height,
        [.. state.Objects.Select(item => new GridObjectState(kinds.ToValue(item.Kind), item.Id, new Position(item.X, item.Y)))]);

    private static EpisodeStep ToStep(StepJson step, SavedNames<ActorAction> actions) => new(
        step.Number,
        step.Turn,
        new ActorId(step.Actor),
        actions.ToValue(step.Action),
        Results.ToValue(step.Result),
        [.. step.Changes.Select(change => new ObjectMove(change.Id, new Position(change.X, change.Y)))]);

    private sealed record RecordingJson(StateJson InitialState, StepJson[] Steps);

    private sealed record StateJson(int Width, int Height, ObjectJson[] Objects);

    // The elements of the lists are structs: for a class the serializer would let a null in a list pass. And a struct needs
    // the attribute, otherwise it is filled without its constructor and a missing field stays 0.
    [method: JsonConstructor]
    private readonly record struct ObjectJson(int Id, string Kind, int X, int Y);

    [method: JsonConstructor]
    private readonly record struct StepJson(
        int Number, int Turn, int Actor, string Action, string Result, ChangeJson[] Changes);

    [method: JsonConstructor]
    private readonly record struct ChangeJson(int Id, int X, int Y);

    /// <summary>The text of every value of an enum in the JSON.</summary>
    private sealed class SavedNames<T>(params (T Value, string Text)[] names)
        where T : struct, Enum
    {
        private readonly Dictionary<T, string> texts = names.ToDictionary(name => name.Value, name => name.Text);
        private readonly Dictionary<string, T> values = names.ToDictionary(name => name.Text, name => name.Value);

        public string ToText(T value) => texts[value];

        public T ToValue(string text) => values.TryGetValue(text, out var value)
            ? value
            : throw new RecordingUnreadableException($"'{text}' is not a known {typeof(T).Name}");
    }
}
