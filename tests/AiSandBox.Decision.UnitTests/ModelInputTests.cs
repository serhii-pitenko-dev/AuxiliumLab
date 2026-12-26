using AiSandBox.Decision.Application;
using AiSandBox.SharedKernel;
using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Decision.UnitTests;

/// <summary>
/// Spec 0013, requirement 7: version 1 of the input.
/// Maps and windows are drawn with the highest Y first, the rows divided by <c>/</c>. In a map
/// <c>?</c> is a cell that is not visible.
/// </summary>
[TestClass]
public sealed class ModelInputTests
{
    private const int OtherNumbers = 6;

    private readonly ModelInputs inputs = new();

    [TestMethod]
    [DataRow(1, 51)]
    [DataRow(3, 251)]
    [DataRow(5, 611)]
    [DataRow(10, 2211)]
    public void SizeGrowsWithTheSquareOfTheRadius(int visionRadius, int size) =>
        Assert.AreEqual(size, inputs.GetSize(ModelInputVersion.WithoutEnemies, visionRadius));

    [TestMethod]
    public void NumbersAreInTheOrderOfTheSpec()
    {
        var input = Write(Start(radius: 1, speed: 4), 1, Observe("??????/#.????/AE????", stepsLeft: 3));

        // Three cells below the grid; one beside it, the actor, the exit; one beside it, the block, the free cell.
        Assert.AreSequenceEqual(
            [
                1, 1, 1, 1, 0, 0, 1, 1, 0, // blocked
                0, 0, 0, 0, 0, 1, 0, 0, 0, // exit
                1, 1, 1, 1, 1, 1, 1, 1, 1, // known
                1, 1, 1, 1, 1, 1, 1, 1, 1, // visible now
                0, 0, 0, 0, 1, 0, 0, 0, 0, // visited
                0, 0, 0.06f, 0.03f, 0.75f, 0,
            ],
            input);
    }

    [TestMethod]
    public void CellsThatWereNeverSeenHaveFiveZeros()
    {
        var input = Write(Start(radius: 2, speed: 1), 2, Observe("???????/??#?.??/??.A.??/???.???/???????/???????"));

        AssertWindows(
            input,
            blocked: "00000/01000/00000/00000/00000",
            exit: "00000/00000/00000/00000/00000",
            known: "00000/01010/01110/00100/00000",
            visible: "00000/01010/01110/00100/00000",
            visited: "00000/00000/00100/00000/00000");
        Assert.AreSequenceEqual([3 / 7f, 0.5f, 0.07f, 0.06f, 1, 0], input[^OtherNumbers..]);
    }

    [TestMethod]
    public void CellThatIsHiddenNowHasWhatWasSeen()
    {
        var episode = Start(radius: 1);
        Write(episode, 1, Observe("E#???/A.???"));

        var input = Write(episode, 1, Observe("??.??/?A.??"));

        AssertWindows(
            input,
            blocked: "010/000/111",
            exit: "100/000/000",
            known: "111/111/111",
            visible: "001/011/111",
            visited: "000/110/000");
    }

    [TestMethod]
    public void NewViewReplacesWhatWasSeen()
    {
        var episode = Start(radius: 1);
        Write(episode, 1, Observe("A#."));

        var input = Write(episode, 1, Observe("A.."));

        Assert.AreEqual("111/100/111", Draw(input, group: 0));
    }

    [TestMethod]
    public void BlockedStepTellsNothingAboutItsCell()
    {
        var episode = Start(radius: 1, speed: 2);

        var before = Write(episode, 1, Observe("A??", stepsLeft: 2));
        var after = Write(episode, 1, Observe("A??", StepResult.Blocked));
        var stayed = Write(episode, 1, Observe("A??", StepResult.Stayed));

        Assert.AreSequenceEqual([1, 0], before[^2..]);
        Assert.AreSequenceEqual([0.5f, 1], after[^2..]);
        Assert.AreSequenceEqual([0.5f, 0], stayed[^2..]);
        Assert.AreSequenceEqual(before[..^OtherNumbers], after[..^OtherNumbers]);
    }

    [TestMethod]
    public void EveryCellWhereTheActorWasIsVisited()
    {
        var episode = Start(radius: 2);
        Write(episode, 2, Observe("A..????"));
        Write(episode, 2, Observe(".A..???"));

        var input = Write(episode, 2, Observe("..A..??"));

        Assert.AreEqual("00000/00000/11100/00000/00000", Draw(input, group: 4));
    }

    [TestMethod]
    public void EpisodesKnowNothingOfEachOther()
    {
        var observation = Observe("?.A.?");
        var expected = Write(Start(radius: 2), 2, observation);

        var (first, second) = (Start(radius: 2), Start(radius: 2));
        Write(first, 2, Observe("#A#E?"));

        Assert.AreSequenceEqual(expected, Write(second, 2, observation));
        Assert.AreSequenceEqual(expected, Write(Start(radius: 2), 2, observation));
        Assert.AreNotEqual(Draw(expected, group: 0), Draw(Write(first, 2, observation), group: 0));
    }

    [TestMethod]
    [DataRow(50)]
    [DataRow(52)]
    public void OtherSizeIsRejected(int size) =>
        Assert.ThrowsExactly<ArgumentException>(() => Start(radius: 1).Write(Observe("A."), new float[size]));

    private IModelInput Start(int radius, int speed = 3) =>
        inputs.StartEpisode(ModelInputVersion.WithoutEnemies, ActorSide.Hero, radius, speed);

    private float[] Write(IModelInput episode, int radius, Observation observation)
    {
        // Full of other numbers, as memory that is used again.
        var input = new float[inputs.GetSize(ModelInputVersion.WithoutEnemies, radius)];
        Array.Fill(input, 7);
        episode.Write(observation, input);
        return input;
    }

    private static void AssertWindows(
        float[] input, string blocked, string exit, string known, string visible, string visited) =>
        Assert.AreSequenceEqual(
            [blocked, exit, known, visible, visited], Enumerable.Range(0, 5).Select(group => Draw(input, group)));

    private static string Draw(float[] input, int group)
    {
        var cells = (input.Length - OtherNumbers) / 5;
        var side = (int)Math.Sqrt(cells);
        return string.Join('/', input.Skip(group * cells).Take(cells).Chunk(side).Reverse().Select(row => string.Concat(row)));
    }

    private static Observation Observe(string map, StepResult? previous = null, int stepsLeft = 1)
    {
        string[] rows = [.. map.Split('/').Reverse()];
        var cells =
            from y in Enumerable.Range(0, rows.Length)
            from x in Enumerable.Range(0, rows[0].Length)
            where rows[y][x] != '?'
            select new VisibleCell(new Position(x, y), GetObjects(rows[y][x]));
        VisibleCell[] visible = [.. cells];
        var actor = visible.Single(cell => cell.Objects is [{ Kind: GridObjectKind.Actor }]).Position;
        return new Observation(new ActorId(1), actor, stepsLeft, previous, rows[0].Length, rows.Length, visible);
    }

    private static VisibleObject[] GetObjects(char cell) => cell switch
    {
        'A' => [new(GridObjectKind.Actor, Transparent: true, Passable: false)],
        'E' => [new(GridObjectKind.Exit, Transparent: true, Passable: true)],
        '#' => [new(GridObjectKind.Block, Transparent: false, Passable: false)],
        _ => [],
    };
}
