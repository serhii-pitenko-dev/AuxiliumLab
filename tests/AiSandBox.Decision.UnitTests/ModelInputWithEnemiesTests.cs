using AiSandBox.Decision.Application;
using AiSandBox.SharedKernel;
using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Decision.UnitTests;

/// <summary>
/// Spec 0014, requirement 13: version 2 of the input. Maps and windows are drawn with the highest Y first, the rows divided by
/// <c>/</c>. <c>H</c> is the hero, <c>1</c> to <c>3</c> are enemies, <c>?</c> is a cell that is not visible.
/// </summary>
[TestClass]
public sealed class ModelInputWithEnemiesTests
{
    private const int OtherNumbers = 6;
    private const int Opponents = 5;
    private const int Mates = 6;
    private const int Speed = 3;

    private readonly ModelInputs inputs = new();

    [TestMethod]
    [DataRow(1, 69)]
    [DataRow(3, 349)]
    [DataRow(5, 853)]
    [DataRow(10, 3093)]
    public void SizeHasTwoMoreGroups(int visionRadius, int size) =>
        Assert.AreEqual(size, inputs.GetSize(ModelInputVersion.WithEnemies, visionRadius));

    [TestMethod]
    public void NumbersOfTheHeroAreInTheOrderOfTheSpec()
    {
        var input = Write(Start(ActorSide.Hero), 'H', "#12/EH./...", stepsLeft: 2);

        Assert.AreSequenceEqual(
            [
                0, 0, 0, 0, 0, 0, 1, 0, 0, // blocked
                0, 0, 0, 1, 0, 0, 0, 0, 0, // exit
                1, 1, 1, 1, 1, 1, 1, 1, 1, // known
                1, 1, 1, 1, 1, 1, 1, 1, 1, // visible now
                0, 0, 0, 0, 1, 0, 0, 0, 0, // visited
                0, 0, 0, 0, 0, 0, 0, 1, 1, // opponents
                0, 0, 0, 0, 0, 0, 0, 0, 0, // mates
                1 / 3f, 1 / 3f, 0.03f, 0.03f, 2 / 3f, 0,
            ],
            input);
    }

    [TestMethod]
    public void NumbersOfAnEnemyAreInTheOrderOfTheSpec()
    {
        var input = Write(Start(ActorSide.Enemy), '2', "#13/E2H/...", stepsLeft: 1);

        Assert.AreSequenceEqual(
            [
                0, 0, 0, 0, 0, 0, 1, 0, 0, // blocked
                0, 0, 0, 1, 0, 0, 0, 0, 0, // exit
                1, 1, 1, 1, 1, 1, 1, 1, 1, // known
                1, 1, 1, 1, 1, 1, 1, 1, 1, // visible now
                0, 0, 0, 0, 1, 0, 0, 0, 0, // visited
                0, 0, 0, 0, 0, 1, 0, 0, 0, // opponents
                0, 0, 0, 0, 0, 0, 0, 1, 1, // mates
                1 / 3f, 1 / 3f, 0.03f, 0.03f, 1 / 3f, 0,
            ],
            input);
    }

    [TestMethod]
    [DataRow(1, 0.9f)]
    [DataRow(2, 0.8f)]
    [DataRow(3, 0.7f)]
    [DataRow(9, 0.1f)]
    [DataRow(10, 0f)]
    [DataRow(11, 0f)]
    public void FreshnessFallsWithTheOwnTurns(int turns, float expected)
    {
        var episode = Start(ActorSide.Hero);
        Assert.AreEqual(1, Write(episode, 'H', "H1?")[Cell(Opponents, 1, 0)]);

        // Steps of the same turn change nothing. The next ones end their turns after one, two or three steps.
        Assert.AreEqual(1, Write(episode, 'H', "H??", stepsLeft: 2)[Cell(Opponents, 1, 0)]);
        float[] input = [];
        for (var turn = 1; turn <= turns; turn++)
        {
            for (var stepsLeft = Speed; stepsLeft > turn % Speed; stepsLeft--)
            {
                input = Write(episode, 'H', "H??", stepsLeft);
            }
        }

        Assert.AreEqual(expected, input[Cell(Opponents, 1, 0)]);
        Assert.AreEqual(expected, input.Skip(Cell(Opponents, -1, -1)).Take(18).Sum(), "Only there.");
    }

    [TestMethod]
    public void OnlyTheLastSightingCounts()
    {
        var episode = Start(ActorSide.Hero);
        Write(episode, 'H', "1??/?H?/???");

        // Its old cell is hidden, so only the new sighting says that it is not there.
        var input = Write(episode, 'H', "???/?H?/??1");

        Assert.AreEqual("000/000/001", Draw(input, Opponents));
    }

    [TestMethod]
    public void SightingIsDroppedWhenItsCellIsSeenWithoutTheActor()
    {
        var episode = Start(ActorSide.Hero);
        Write(episode, 'H', "1??/?H?/2??");
        Assert.AreEqual("100/000/100", Draw(Write(episode, 'H', "???/?H?/???", stepsLeft: 2), Opponents));

        // Enemy 2 is in the cell of enemy 1 now.
        Assert.AreEqual("100/000/000", Draw(Write(episode, 'H', "2??/?H?/.??"), Opponents));
        Assert.AreEqual("000/000/000", Draw(Write(episode, 'H', ".??/?H?/???"), Opponents));
        Assert.AreEqual("000/000/000", Draw(Write(episode, 'H', "???/?H?/???"), Opponents), "It does not come back.");
    }

    /// <summary>Enemy 1 was seen in the corner, went away unseen and enemy 2 came there.</summary>
    [TestMethod]
    public void ActorInTheOldCellOfAnotherReplacesItsSighting()
    {
        var episode = Start(ActorSide.Enemy);
        Write(episode, '3', "1??/?3?/???");
        Write(episode, '3', "2??/?3?/???");

        var input = Write(episode, '3', "???/?3?/???");

        Assert.AreEqual(0.9f, input[Cell(Mates, -1, 1)]);
        Assert.AreEqual("000/000/000", Draw(input, Opponents));
    }

    [TestMethod]
    public void SightingOutsideTheWindowIsKept()
    {
        var episode = Start(ActorSide.Hero);
        Write(episode, 'H', "1H????");
        var away = Write(episode, 'H', "???H??", stepsLeft: 2);
        var back = Write(episode, 'H', "??H???");
        var next = Write(episode, 'H', "?H????");

        Assert.AreEqual(0, away.Skip(Cell(Opponents, -1, -1)).Take(18).Sum());
        Assert.AreEqual(0, back.Skip(Cell(Opponents, -1, -1)).Take(18).Sum());
        Assert.AreEqual(0.8f, next[Cell(Opponents, -1, 0)]);
    }

    [TestMethod]
    public void EverythingElseIsAsInVersion1()
    {
        string[] maps = ["#?1.E/.H.??/2.???", "??1.E/..H.?/?#.??", "????E/..?H./?#?.1"];
        var (first, second) = (inputs.StartEpisode(ModelInputVersion.WithoutEnemies, ActorSide.Hero, 1, Speed), Start(ActorSide.Hero));
        foreach (var map in maps)
        {
            var expected = new float[inputs.GetSize(ModelInputVersion.WithoutEnemies, 1)];
            first.Write(Observe(map, 'H', stepsLeft: 2), expected);

            var input = Write(second, 'H', map, stepsLeft: 2);

            Assert.AreSequenceEqual(expected[..^OtherNumbers], input[..Cell(Opponents, -1, -1)]);
            Assert.AreSequenceEqual(expected[^OtherNumbers..], input[^OtherNumbers..]);
        }
    }

    [TestMethod]
    public void EpisodesKnowNothingOfEachOther()
    {
        var (first, second) = (Start(ActorSide.Enemy), Start(ActorSide.Enemy));
        Write(first, '1', "1H?");
        Write(second, '2', "2??");

        Assert.AreEqual(0.9f, Write(first, '1', "1??")[Cell(Opponents, 1, 0)]);
        Assert.AreEqual(0, Write(second, '2', "2??")[Cell(Opponents, 1, 0)]);
    }

    [TestMethod]
    public void VersionThatTheSideCannotHaveIsRejected()
    {
        Assert.ThrowsExactly<ArgumentException>(
            () => inputs.StartEpisode(ModelInputVersion.WithoutEnemies, ActorSide.Enemy, 1, Speed));
        foreach (var version in new[] { 0, 3 })
        {
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => inputs.StartEpisode(version, ActorSide.Hero, 1, Speed));
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => inputs.GetSize(version, 1));
        }
    }

    /// <summary>The place in the input of a cell of the window with radius 1, by its distance to the actor.</summary>
    private static int Cell(int group, int x, int y) => (group * 9) + ((y + 1) * 3) + x + 1;

    private static string Draw(float[] input, int group) =>
        string.Join('/', input.Skip(group * 9).Take(9).Chunk(3).Reverse().Select(row => string.Concat(row)));

    private IModelInput Start(ActorSide side) => inputs.StartEpisode(ModelInputVersion.WithEnemies, side, 1, Speed);

    /// <param name="stepsLeft">With all of them a new turn begins.</param>
    private float[] Write(IModelInput episode, char actor, string map, int stepsLeft = Speed)
    {
        // Full of other numbers, as memory that is used again.
        var input = new float[inputs.GetSize(ModelInputVersion.WithEnemies, 1)];
        Array.Fill(input, 7);
        episode.Write(Observe(map, actor, stepsLeft), input);
        return input;
    }

    private static Observation Observe(string map, char actor, int stepsLeft)
    {
        string[] rows = [.. map.Split('/').Reverse()];
        var cells = (
            from y in Enumerable.Range(0, rows.Length)
            from x in Enumerable.Range(0, rows[0].Length)
            select (Sign: rows[y][x], Position: new Position(x, y))).ToArray();
        return new Observation(
            GetId(actor),
            cells.Single(cell => cell.Sign == actor).Position,
            stepsLeft,
            PreviousResult: null,
            rows[0].Length,
            rows.Length,
            [.. cells.Where(cell => cell.Sign != '?').Select(cell => new VisibleCell(cell.Position, GetObjects(cell.Sign)))]);
    }

    private static ActorId GetId(char sign) => new(sign == 'H' ? 1 : 100 + sign - '0');

    private static VisibleObject[] GetObjects(char cell) => cell switch
    {
        'H' => [new(GridObjectKind.Actor, Transparent: true, Passable: false, GetId(cell))],
        >= '1' and <= '3' => [new(GridObjectKind.Enemy, Transparent: true, Passable: false, GetId(cell))],
        'E' => [new(GridObjectKind.Exit, Transparent: true, Passable: true)],
        '#' => [new(GridObjectKind.Block, Transparent: false, Passable: false)],
        _ => [],
    };
}
