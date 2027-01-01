using AiSandBox.Simulation.Application.Recordings;
using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.UnitTests;

/// <summary>
/// Files of each format version, written by hand from the spec. They are never changed: whoever raises the version adds new
/// ones, and these stay readable.
/// </summary>
[TestClass]
public sealed class SavedFormatTests
{
    private const string World = "..#./A#.E/....";

    private const string WorldWithEnemies =
        "4x3: Exit 2 at (3, 2), Enemy 4 at (0, 2), Block 5 at (1, 1), Actor 7 at (0, 0), Enemy 9 at (3, 0)";

    [TestMethod]
    public void RecordingOfVersion1IsReadable()
    {
        var recorded = RecordingFormat.ReadRecording(1, ReadFile("recording-v1.json"));

        AssertWorld(World, recorded.InitialState);
        string[] states =
        [
            World, World, "A.#./.#.E/....", World, "..#./.#.E/A...", "..#./.#.E/A...", "..#./.#.E/.A..", "..#./.#.E/A...",
            "..#./.#.E/.A..", "..#./.#.E/..A.", "..#./.#AE/....", "..#./.#.X/....",
        ];
        Assert.HasCount(states.Length - 1, recorded.Steps);
        for (var step = 0; step < states.Length; step++)
        {
            AssertWorld(states[step], recorded.GetStateAfter(step));
        }

        string[] steps =
        [
            "1 1 actor 7 Right Blocked",
            "2 1 actor 7 Up Moved 7 to (0, 2)",
            "3 1 actor 7 Down Moved 7 to (0, 1)",
            "4 2 actor 7 Down Moved 7 to (0, 0)",
            "5 2 actor 7 Stay Stayed",
            "6 2 actor 7 Right Moved 7 to (1, 0)",
            "7 3 actor 7 Left Moved 7 to (0, 0)",
            "8 3 actor 7 Right Moved 7 to (1, 0)",
            "9 3 actor 7 Right Moved 7 to (2, 0)",
            "10 4 actor 7 Up Moved 7 to (2, 1)",
            "11 4 actor 7 Right Moved 7 to (3, 1)",
        ];
        Assert.AreSequenceEqual(steps, recorded.Steps.Select(TextWorld.Describe));
    }

    [TestMethod]
    public void RecordingOfVersion2IsReadable()
    {
        const string world = "...E/.A../#.#.";

        var recorded = RecordingFormat.ReadRecording(2, ReadFile("recording-v2.json"));

        AssertWorld(world, recorded.InitialState);
        string[] steps =
        [
            "1 1 actor 7 DownLeft Blocked",
            "2 1 actor 7 UpLeft Moved 7 to (0, 2)",
            "3 1 actor 7 UpLeft Blocked",
            "4 2 actor 7 DownRight Moved 7 to (1, 1)",
            "5 2 actor 7 DownRight Blocked",
            "6 2 actor 7 UpRight Moved 7 to (2, 2)",
            "7 3 actor 7 DownLeft Moved 7 to (1, 1)",
            "8 3 actor 7 Stay Stayed",
            "9 4 actor 7 Right Moved 7 to (2, 1)",
            "10 4 actor 7 UpRight Moved 7 to (3, 2)",
        ];
        Assert.AreSequenceEqual(steps, recorded.Steps.Select(TextWorld.Describe));
        AssertWorld("...X/..../#.#.", recorded.GetStateAfter(steps.Length));
    }

    [TestMethod]
    public void ReadyMapOfVersion1IsReadable() =>
        AssertWorld(World, RecordingFormat.ReadReadyMap(1, ReadFile("ready-map-v1.json")));

    /// <summary>With two enemies, the second of which catches the actor.</summary>
    [TestMethod]
    public void RecordingOfVersion3IsReadable()
    {
        var recorded = RecordingFormat.ReadRecording(3, ReadFile("recording-v3.json"));

        Assert.AreEqual(WorldWithEnemies, TextWorld.Describe(recorded.InitialState));
        string[] steps =
        [
            "1 1 actor 7 Right Moved 7 to (1, 0)",
            "2 1 actor 7 Up Blocked",
            "3 1 actor 4 Right Moved 4 to (1, 2)",
            "4 1 actor 9 Left Moved 9 to (2, 0)",
            "5 2 actor 7 Stay Stayed",
            "6 2 actor 7 UpRight Moved 7 to (2, 1)",
            "7 2 actor 4 Stay Stayed",
            "8 2 actor 9 Up Moved 9 to (2, 1)",
        ];
        Assert.AreSequenceEqual(steps, recorded.Steps.Select(TextWorld.Describe));
        Assert.AreEqual(
            "4x3: Exit 2 at (3, 2), Enemy 4 at (1, 2), Block 5 at (1, 1), Actor 7 at (2, 1), Enemy 9 at (2, 1)",
            TextWorld.Describe(recorded.GetStateAfter(steps.Length)));
    }

    /// <summary>The steps of the hero have probabilities except one, those of the enemies have none.</summary>
    [TestMethod]
    public void RecordingOfVersion4IsReadable()
    {
        var recorded = RecordingFormat.ReadRecording(4, ReadFile("recording-v4.json"));

        Assert.AreEqual(WorldWithEnemies, TextWorld.Describe(recorded.InitialState));
        string[] steps =
        [
            "1 1 actor 7 Right Moved 7 to (1, 0)",
            "2 1 actor 7 Up Blocked",
            "3 1 actor 4 Right Moved 4 to (1, 2)",
            "4 1 actor 9 Left Moved 9 to (2, 0)",
            "5 2 actor 7 UpRight Moved 7 to (2, 1)",
            "6 2 actor 7 Stay Stayed",
            "7 2 actor 4 Stay Stayed",
            "8 2 actor 9 Up Moved 9 to (2, 1)",
        ];
        Assert.AreSequenceEqual(steps, recorded.Steps.Select(TextWorld.Describe));
        Assert.AreSequenceEqual(
            [
                new(1, 2, 3, 60, 4, 5, 6, 7, 12), new(100, 0, 0, 0, 0, 0, 0, 0, 0), null, null,
                new(11, 11, 11, 11, 11, 11, 11, 11, 11), null, null, null,
            ],
            recorded.Steps.Select(step => step.Probabilities));
    }

    [TestMethod]
    public void ReadyMapOfVersion2IsReadable() => Assert.AreEqual(
        WorldWithEnemies, TextWorld.Describe(RecordingFormat.ReadReadyMap(2, ReadFile("ready-map-v2.json"))));

    /// <summary>The ids of the file are not those that <see cref="TextWorld"/> gives.</summary>
    private static void AssertWorld(string expected, WorldState state)
    {
        var world = TextWorld.Parse(expected);
        Assert.AreEqual((world.Width, world.Height), (state.Width, state.Height));
        Assert.AreSequenceEqual(
            world.Objects.Select(item => (item.Kind, item.Position.X, item.Position.Y)).Order(),
            state.Objects.Select(item => (item.Kind, item.Position.X, item.Position.Y)).Order());
        Assert.AreSequenceEqual([2, 5, 7, 9], state.Objects.Select(item => item.Id).Order());
        Assert.AreEqual(7, state.Objects.Single(item => item.Kind == GridObjectKind.Actor).Id);
        Assert.AreEqual(2, state.Objects.Single(item => item.Kind == GridObjectKind.Exit).Id);
    }

    private static byte[] ReadFile(string name) =>
        File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", name));
}
