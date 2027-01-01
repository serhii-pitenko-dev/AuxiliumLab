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
    public const int RecordingVersion = 4;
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

    /// <summary>
    /// Of the recordings from version 3 on and the ready maps of version 2, which differ from the version before only in the enemies.
    /// </summary>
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
    public static RecordedEpisode ReadRecording(int version, byte[] body) => version switch
    {
        1 => ReadBeforeProbabilities(body, KindsBeforeEnemies, ActionsOfVersion1),
        2 => ReadBeforeProbabilities(body, KindsBeforeEnemies, Actions),
        3 => ReadBeforeProbabilities(body, Kinds, Actions),
        RecordingVersion => ReadCurrent(body),
        _ => throw UnknownVersion(version),
    };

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

    /// <summary>Version 4 differs from version 3 only in the probabilities of a step, which can be missing.</summary>
    private static RecordedEpisode ReadCurrent(byte[] body)
    {
        var recording = Parse<RecordingJson>(body);
        return new RecordedEpisode(
            ToState(recording.InitialState, Kinds),
            [
                .. recording.Steps.Select(step => ToStep(
                    step.WithoutProbabilities(),
                    Actions,
                    step.Probabilities is { } given ? ToProbabilities(given) : null)),
            ]);
    }

    private static RecordedEpisode ReadBeforeProbabilities(
        byte[] body, SavedNames<GridObjectKind> kinds, SavedNames<ActorAction> actions)
    {
        var recording = Parse<RecordingJsonBeforeProbabilities>(body);
        return new RecordedEpisode(
            ToState(recording.InitialState, kinds),
            [.. recording.Steps.Select(step => ToStep(step, actions, probabilities: null))]);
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
        [.. step.Changes.Select(change => new ChangeJson(change.ObjectId, change.Position.X, change.Position.Y))],
        step.Probabilities?.ToArray()!);

    private static WorldState ToState(StateJson state, SavedNames<GridObjectKind> kinds) => new(
        state.Width,
        state.Height,
        [.. state.Objects.Select(item => new GridObjectState(kinds.ToValue(item.Kind), item.Id, new Position(item.X, item.Y)))]);

    private static EpisodeStep ToStep(
        StepJsonBeforeProbabilities step, SavedNames<ActorAction> actions, MoveProbabilities? probabilities) => new(
        step.Number,
        step.Turn,
        new ActorId(step.Actor),
        actions.ToValue(step.Action),
        Results.ToValue(step.Result),
        [.. step.Changes.Select(change => new ObjectMove(change.Id, new Position(change.X, change.Y)))])
    {
        Probabilities = probabilities,
    };

    private static MoveProbabilities ToProbabilities(int[] percents)
    {
        var wrong = Array.FindIndex(percents, percent => percent is < 0 or > 100);
        if (wrong >= 0)
        {
            throw new RecordingUnreadableException($"{percents[wrong]} is not a probability in percent");
        }

        return percents is [var up, var down, var left, var right, var stay, var upLeft, var upRight, var downLeft, var downRight]
            ? new MoveProbabilities(
                (byte)up,
                (byte)down,
                (byte)left,
                (byte)right,
                (byte)stay,
                (byte)upLeft,
                (byte)upRight,
                (byte)downLeft,
                (byte)downRight)
            : throw new RecordingUnreadableException($"a step has {percents.Length} probabilities");
    }

    private sealed record RecordingJson(StateJson InitialState, StepJson[] Steps);

    /// <summary>Up to version 3. Not one generic type for both: the serializer would let a null pass.</summary>
    private sealed record RecordingJsonBeforeProbabilities(StateJson InitialState, StepJsonBeforeProbabilities[] Steps);

    private sealed record StateJson(int Width, int Height, ObjectJson[] Objects);

    // The elements of the lists are structs: for a class the serializer would let a null in a list pass. And a struct needs
    // the attribute, otherwise it is filled without its constructor and a missing field stays 0.
    [method: JsonConstructor]
    private readonly record struct ObjectJson(int Id, string Kind, int X, int Y);

    [method: JsonConstructor]
    private readonly record struct StepJsonBeforeProbabilities(
        int Number, int Turn, int Actor, string Action, string Result, ChangeJson[] Changes);

    /// <param name="Probabilities">
    /// Null when the member is missing. Not a nullable type: so a null in the JSON is an error.
    /// </param>
    [method: JsonConstructor]
    private readonly record struct StepJson(
        int Number,
        int Turn,
        int Actor,
        string Action,
        string Result,
        ChangeJson[] Changes,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int[] Probabilities = null!)
    {
        public StepJsonBeforeProbabilities WithoutProbabilities() => new(Number, Turn, Actor, Action, Result, Changes);
    }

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
