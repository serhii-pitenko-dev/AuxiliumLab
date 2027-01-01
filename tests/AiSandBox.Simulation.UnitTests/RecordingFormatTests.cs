using System.Text;
using System.Text.Json.Nodes;
using AiSandBox.SharedKernel;
using AiSandBox.Simulation.Application.Recordings;
using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.UnitTests;

/// <summary>The saved JSON of recordings and ready maps, written and read.</summary>
[TestClass]
public sealed class RecordingFormatTests
{
    private const string Map =
        """{"width":3,"height":2,"objects":[{"id":1,"kind":"actor","x":0,"y":0},{"id":2,"kind":"exit","x":2,"y":0},{"id":3,"kind":"block","x":1,"y":1}]}""";

    /// <summary>The example of requirement 6.</summary>
    private const string Recorded =
        $$"""
        {"initialState":{{Map}},"steps":[
        {"number":1,"turn":1,"actor":1,"action":"right","result":"moved","changes":[{"id":1,"x":1,"y":0}]},
        {"number":2,"turn":1,"actor":1,"action":"up","result":"blocked","changes":[]},
        {"number":3,"turn":1,"actor":1,"action":"right","result":"moved","changes":[{"id":1,"x":2,"y":0}]}]}
        """;

    private static readonly WorldState World = new(3, 2,
    [
        new(GridObjectKind.Actor, 1, new Position(0, 0)),
        new(GridObjectKind.Exit, 2, new Position(2, 0)),
        new(GridObjectKind.Block, 3, new Position(1, 1)),
    ]);

    private static readonly EpisodeStep[] Steps =
    [
        new(1, 1, new ActorId(1), ActorAction.Right, StepResult.Moved, [new ObjectMove(1, new Position(1, 0))]),
        new(2, 1, new ActorId(1), ActorAction.Up, StepResult.Blocked, []),
        new(3, 1, new ActorId(1), ActorAction.Right, StepResult.Moved, [new ObjectMove(1, new Position(2, 0))]),
    ];

    [TestMethod]
    public void WritesTheDocumentedForm()
    {
        Assert.AreEqual(
            Recorded.ReplaceLineEndings(string.Empty), Encoding.UTF8.GetString(RecordingFormat.WriteRecording(World, Steps)));
        Assert.AreEqual(Map, Encoding.UTF8.GetString(RecordingFormat.WriteReadyMap(World)));
    }

    [TestMethod]
    [DataRow(1, 1)]
    [DataRow(2, 1)]
    [DataRow(3, 2)]
    [DataRow(4, 2)]
    public void ReadsTheDocumentedForm(int version, int readyMapVersion)
    {
        var recorded = RecordingFormat.ReadRecording(version, Encoding.UTF8.GetBytes(Recorded));

        AssertEqual(World, Steps, recorded.InitialState, recorded.Steps);
        Assert.AreEqual(
            TextWorld.Describe(World), TextWorld.Describe(RecordingFormat.ReadReadyMap(readyMapVersion, Encoding.UTF8.GetBytes(Map))));
    }

    [TestMethod]
    public void EveryKindActionAndResultComesBack()
    {
        var steps = Enum.GetValues<ActorAction>()
            .SelectMany(action => Enum.GetValues<StepResult>().Select(result => (action, result)))
            .Select((item, index) => new EpisodeStep(index + 1, index + 1, new ActorId(1), item.action, item.result, []))
            .ToArray();

        var world = World with { Objects = [.. World.Objects, new(GridObjectKind.Enemy, 4, new Position(0, 1))] };
        Assert.IsTrue(Enum.GetValues<GridObjectKind>().All(kind => world.Objects.Any(item => item.Kind == kind)));

        var recorded = RecordingFormat.ReadRecording(
            RecordingFormat.RecordingVersion, RecordingFormat.WriteRecording(world, steps));

        AssertEqual(world, steps, recorded.InitialState, recorded.Steps);
        Assert.AreEqual(
            TextWorld.Describe(world),
            TextWorld.Describe(RecordingFormat.ReadReadyMap(
                RecordingFormat.ReadyMapVersion, RecordingFormat.WriteReadyMap(world))));
    }

    [TestMethod]
    public void EveryMissingOrNullFieldIsUnreadable()
    {
        // The map: 3 fields and 4 of each object. The recording: 2, the map, 6 of each step and 3 of each change.
        Assert.AreEqual(3 + (3 * 4), CheckFields(Map, ReadMap));
        Assert.AreEqual(2 + 15 + (3 * 6) + (2 * 3), CheckFields(Recorded, ReadRecording));

        static int CheckFields(string json, Action<string> read)
        {
            var count = GetFields(JsonNode.Parse(json)).Count();
            for (var index = 0; index < count; index++)
            {
                var missing = JsonNode.Parse(json)!;
                var (parent, name) = GetFields(missing).ElementAt(index);
                parent.Remove(name);
                AssertUnreadable(() => read(missing.ToJsonString()));

                var isNull = JsonNode.Parse(json)!;
                (parent, name) = GetFields(isNull).ElementAt(index);
                parent[name] = null;
                AssertUnreadable(() => read(isNull.ToJsonString()));
            }

            return count;
        }
    }

    [TestMethod]
    [DataRow("\"actor\",", "\"Actor\",", DisplayName = "Upper case")]
    [DataRow("\"exit\"", "\"door\"", DisplayName = "Unknown kind")]
    [DataRow("\"exit\"", "2", DisplayName = "Number instead of a text")]
    [DataRow("\"up\"", "\"jump\"", DisplayName = "Unknown action")]
    [DataRow("\"blocked\"", "\"lost\"", DisplayName = "Unknown result")]
    [DataRow("\"width\":3", "\"width\":\"3\"", DisplayName = "Text instead of a number")]
    [DataRow("\"width\":3", "\"width\":3.5", DisplayName = "Not a whole number")]
    [DataRow("\"width\":3", "\"width\":3000000000", DisplayName = "Too large")]
    [DataRow("\"number\":2", "\"number\":4", DisplayName = "A gap in the numbers")]
    [DataRow("\"actor\":1", "\"actor\":9", DisplayName = "Unknown actor")]
    [DataRow("[{\"id\":1,\"x\":2", "[{\"id\":9,\"x\":2", DisplayName = "Change of an unknown object")]
    [DataRow("\"width\":3", "\"width\":0", DisplayName = "No width")]
    [DataRow("\"width\":3", "\"width\":-1", DisplayName = "Negative width")]
    [DataRow("\"height\":2", "\"height\":101", DisplayName = "Higher than the limit")]
    [DataRow("\"x\":1,\"y\":1", "\"x\":1,\"y\":2", DisplayName = "Object outside the grid")]
    [DataRow("\"exit\"", "\"block\"", DisplayName = "No exit")]
    [DataRow("\"block\"", "\"exit\"", DisplayName = "Two exits")]
    [DataRow("\"block\"", "\"actor\"", DisplayName = "Two actors")]
    [DataRow("\"id\":3", "\"id\":0", DisplayName = "Id below 1")]
    [DataRow("\"id\":3", "\"id\":2", DisplayName = "Repeated id")]
    [DataRow("[{\"id\":1,\"x\":1,\"y\":0", "[{\"id\":1,\"x\":-7,\"y\":900", DisplayName = "Change to outside the grid")]
    [DataRow("[{\"id\":1,\"x\":2", "[{\"id\":1,\"x\":3", DisplayName = "Last change to the cell next to the grid")]
    [DataRow("\"changes\":[]", "\"changes\":[null]", DisplayName = "Null in a list")]
    [DataRow("\"changes\":[]", "\"changes\":{}", DisplayName = "Object instead of a list")]
    public void WrongValueIsUnreadable(string old, string changed)
    {
        Assert.Contains(old, Recorded);
        AssertUnreadable(() => ReadRecording(Recorded.Replace(old, changed, StringComparison.Ordinal)));
    }

    [TestMethod]
    [DataRow("null")]
    [DataRow("[]")]
    [DataRow("{}")]
    [DataRow("")]
    [DataRow("""{"initialState":""")]
    public void OtherJsonIsUnreadable(string json)
    {
        AssertUnreadable(() => ReadRecording(json));
        AssertUnreadable(() => ReadMap(json));
    }

    [TestMethod]
    [DataRow("up-left", ActorAction.UpLeft)]
    [DataRow("up-right", ActorAction.UpRight)]
    [DataRow("down-left", ActorAction.DownLeft)]
    [DataRow("down-right", ActorAction.DownRight)]
    public void DiagonalActionIsKnownFromVersion2On(string name, ActorAction action)
    {
        var json = Encoding.UTF8.GetBytes(Recorded.Replace("\"up\"", $"\"{name}\"", StringComparison.Ordinal));

        Assert.AreEqual(action, RecordingFormat.ReadRecording(2, json).Steps[1].Action);
        AssertUnreadable(() => RecordingFormat.ReadRecording(1, json));
    }

    [TestMethod]
    [DataRow(0)]
    [DataRow(5)]
    [DataRow(-1)]
    public void UnknownVersionIsUnreadable(int version)
    {
        AssertUnreadable(() => RecordingFormat.ReadRecording(version, Encoding.UTF8.GetBytes(Recorded)));
        AssertUnreadable(() => RecordingFormat.ReadReadyMap(version, Encoding.UTF8.GetBytes(Map)));
    }

    [TestMethod]
    [DataRow(3)]
    [DataRow(4)]
    public void ReadyMapHasOnlyTwoVersions(int version) =>
        AssertUnreadable(() => RecordingFormat.ReadReadyMap(version, Encoding.UTF8.GetBytes(Map)));

    /// <summary>Spec 0023, AC-28: a list in the step that has probabilities, and no member in the others.</summary>
    [TestMethod]
    public void ProbabilitiesAreAListOfNumbersOrMissing()
    {
        var probabilities = new MoveProbabilities(0, 1, 2, 3, 4, 5, 6, 7, 100);
        EpisodeStep[] steps = [Steps[0], Steps[1] with { Probabilities = probabilities }, Steps[2]];

        var json = Encoding.UTF8.GetString(RecordingFormat.WriteRecording(World, steps));

        Assert.AreEqual(WithProbabilities("[0,1,2,3,4,5,6,7,100]"), json);
        Assert.AreSequenceEqual(
            [null, probabilities, null],
            RecordingFormat.ReadRecording(4, Encoding.UTF8.GetBytes(json)).Steps.Select(step => step.Probabilities));
    }

    [TestMethod]
    [DataRow("[1,2,3,4,5,6,7,8]")]
    [DataRow("[1,2,3,4,5,6,7,8,9,10]")]
    [DataRow("[]")]
    [DataRow("[1,2,3,4,5,6,7,8,-1]")]
    [DataRow("[101,2,3,4,5,6,7,8,9]")]
    [DataRow("[1,2,3,4,1.5,6,7,8,9]")]
    [DataRow("[1,2,3,4,257,6,7,8,9]")]
    [DataRow("[1,2,3,4,null,6,7,8,9]")]
    [DataRow("[1,2,3,4,\"5\",6,7,8,9]")]
    [DataRow("null")]
    [DataRow("\"AQIDBAUGBwgJ\"", DisplayName = "Nine bytes as a text")]
    [DataRow("{}")]
    [DataRow("7")]
    public void WrongProbabilitiesAreUnreadableOnlyInTheVersionThatHasThem(string probabilities)
    {
        var json = Encoding.UTF8.GetBytes(WithProbabilities(probabilities));

        AssertUnreadable(() => RecordingFormat.ReadRecording(4, json));
        for (var version = 1; version <= 3; version++)
        {
            var recorded = RecordingFormat.ReadRecording(version, json);
            AssertEqual(World, Steps, recorded.InitialState, recorded.Steps);
            Assert.IsTrue(recorded.Steps.All(step => step.Probabilities is null));
        }
    }

    [TestMethod]
    public void EarlierVersionsIgnoreProbabilities() => Assert.IsNull(RecordingFormat.ReadRecording(
        3, Encoding.UTF8.GetBytes(WithProbabilities("[1,2,3,4,5,6,7,8,9]"))).Steps[1].Probabilities);

    [TestMethod]
    public void EnemyIsKnownFromTheNewVersionsOn()
    {
        var map = Encoding.UTF8.GetBytes(Map.Replace("\"block\"", "\"enemy\"", StringComparison.Ordinal));
        var recorded = Encoding.UTF8.GetBytes(Recorded.Replace("\"block\"", "\"enemy\"", StringComparison.Ordinal));

        Assert.AreEqual(GridObjectKind.Enemy, RecordingFormat.ReadReadyMap(2, map).Objects[2].Kind);
        Assert.AreEqual(GridObjectKind.Enemy, RecordingFormat.ReadRecording(3, recorded).InitialState.Objects[2].Kind);
        AssertUnreadable(() => RecordingFormat.ReadReadyMap(1, map));
        AssertUnreadable(() => RecordingFormat.ReadRecording(1, recorded));
        AssertUnreadable(() => RecordingFormat.ReadRecording(2, recorded));
    }

    /// <summary>Its form is right, but no episode could start from it.</summary>
    [TestMethod]
    [DataRow("\"exit\"", "\"actor\"")]
    [DataRow("\"id\":2", "\"id\":1")]
    [DataRow("\"width\":3", "\"width\":2")]
    public void InvalidReadyMapIsUnreadable(string old, string changed)
    {
        Assert.Contains(old, Map);
        AssertUnreadable(() => ReadMap(Map.Replace(old, changed, StringComparison.Ordinal)));
    }

    /// <summary>The documented form with this member in the second step.</summary>
    private static string WithProbabilities(string value) => Recorded.ReplaceLineEndings(string.Empty).Replace(
        "\"changes\":[]", $"\"changes\":[],\"probabilities\":{value}", StringComparison.Ordinal);

    private static void ReadRecording(string json) =>
        RecordingFormat.ReadRecording(RecordingFormat.RecordingVersion, Encoding.UTF8.GetBytes(json));

    private static void ReadMap(string json) => 
        RecordingFormat.ReadReadyMap(RecordingFormat.ReadyMapVersion, Encoding.UTF8.GetBytes(json));

    private static void AssertUnreadable(Action read) => Assert.AreEqual(
        ErrorCodes.RecordingUnreadable, Assert.ThrowsExactly<RecordingUnreadableException>(read).Code);

    /// <summary>All fields of all objects in it.</summary>
    private static IEnumerable<(JsonObject Parent, string Name)> GetFields(JsonNode? node) => node switch
    {
        JsonObject item => item.SelectMany(field => GetFields(field.Value).Prepend((item, field.Key))),
        JsonArray list => list.SelectMany(GetFields),
        _ => [],
    };

    private static void AssertEqual(
        WorldState expectedState, IEnumerable<EpisodeStep> expectedSteps, WorldState state, IEnumerable<EpisodeStep> steps)
    {
        Assert.AreEqual(TextWorld.Describe(expectedState), TextWorld.Describe(state));
        CollectionAssert.AreEqual(
            expectedSteps.Select(TextWorld.Describe).ToList(), steps.Select(TextWorld.Describe).ToList());
    }
}
