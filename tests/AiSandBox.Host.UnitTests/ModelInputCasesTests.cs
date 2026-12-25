using AiSandBox.Decision.Contracts;
using AiSandBox.SharedKernel;
using AiSandBox.Simulation.Contracts;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace AiSandBox.Host.UnitTests;

/// <summary>
/// Spec 0013, requirement 7: what a model gets on hand-written maps in whole episodes, with the real field of view. The top row
/// of a map or window is the one with the largest Y.
/// </summary>
[TestClass]
public sealed class ModelInputCasesTests : IAsyncDisposable
{
    private const int OtherNumbers = 6;

    private readonly Models models = new();
    private readonly HostFactory factory = new();
    private readonly WebApplicationFactory<Program> host;

    public ModelInputCasesTests() => host = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(
        services => services.AddSingleton<IModelEvaluatorFactory>(models)));

    public required TestContext TestContext { get; init; }

    public async ValueTask DisposeAsync()
    {
        await host.DisposeAsync();
        await factory.DisposeAsync();
    }

    /// <summary>
    /// The first input on every map of <see cref="VisionCases"/> with one exit, which is put on a hidden cell when the map has
    /// none. The signs say what the actor sees, so they also say all numbers of the window.
    /// </summary>
    [TestMethod]
    public async Task FirstInputHasWhatTheSignsOfTheMapSay()
    {
        var cases = VisionCases.All.Where(item => item.Radius is >= 1 and <= 10).Select(WithOneExit)
            .Where(item => item.IsReadyMap).ToArray();
        foreach (var radius in new[] { 1, 2, 5 })
        {
            Assert.IsTrue(cases.Any(item => item.Radius == radius), $"Radius {radius}");
        }

        var differences = new List<string>();
        foreach (var item in cases)
        {
            var input = (await PlayAsync(item.Rows, item.Radius, ActorAction.Stay))[0];
            var expected = GetExpected(item);
            if (!expected.SequenceEqual(input))
            {
                differences.Add($"{item.Name}\n  expected {string.Join(' ', expected)}\n  actual   {string.Join(' ', input)}");
            }
        }

        Assert.IsEmpty(differences, string.Join('\n', differences));
    }

    /// <summary>
    /// After one step to the right. The exit was seen from the corner and is too far away now, the cell behind the block and the
    /// block in the other corner were never seen.
    /// </summary>
    [TestMethod]
    public async Task HiddenCellsKeepWhatWasSeenWithRadius5()
    {
        var inputs = await PlayAsync(
            ["E.....#", ".......", ".......", ".......", ".......", "A....#."], radius: 5, ActorAction.Right, ActorAction.Stay);

        const string below = "11111111111/11111111111/11111111111/11111111111/11111111111";
        const string free = "00000000000/00000000000/00000000000/00000000000/00000000000";
        AssertWindows(
            inputs[1],
            blocked: $"11110000000/11110000000/11110000000/11110000000/11110000000/11110000010/{below}",
            exit: $"00001000000/{free}/{free}",
            known: $"11111100000/11111111100/11111111110/11111111110/11111111110/11111111110/{below}",
            visible: $"11110100000/11111111100/11111111110/11111111110/11111111110/11111111110/{below}",
            visited: $"{free}/00001100000/{free}");
        Assert.AreSequenceEqual([1 / 7f, 0, 0.07f, 0.06f, 2 / 3f, 0], inputs[1][^OtherNumbers..]);
    }

    /// <summary>With radius 1 there are no diagonal cells, so every step hides cells of the window.</summary>
    [TestMethod]
    public async Task HiddenCellsKeepWhatWasSeenWithRadius1()
    {
        var inputs = await PlayAsync(["#..E", "A..."], radius: 1, ActorAction.Up, ActorAction.Right, ActorAction.Stay);

        AssertWindows(inputs[0], "110/100/111", "000/000/000", "110/111/111", "110/111/111", "000/010/000");
        AssertWindows(inputs[1], "110/100/111", "000/000/000", "110/111/111", "110/111/111", "000/010/000");
        AssertWindows(inputs[2], "100/000/111", "000/000/000", "110/111/111", "010/111/111", "000/110/000");
        Assert.AreSequenceEqual([0, 0, 0.04f, 0.02f, 1, 0], inputs[0][^OtherNumbers..]);
        Assert.AreSequenceEqual([0, 0, 0.04f, 0.02f, 2 / 3f, 1], inputs[1][^OtherNumbers..]);
        Assert.AreSequenceEqual([0.25f, 0, 0.04f, 0.02f, 1 / 3f, 0], inputs[2][^OtherNumbers..]);
    }

    /// <summary>A wall hides the right side, where the two worlds differ, also in cells of the window.</summary>
    [TestMethod]
    [DataRow(1)]
    [DataRow(2)]
    [DataRow(5)]
    public async Task CellsThatWereNeverVisibleChangeNothing(int radius)
    {
        ActorAction[] actions =
        [
            ActorAction.Right, ActorAction.Up, ActorAction.Down, ActorAction.Left, ActorAction.Right, ActorAction.Right,
        ];

        var one = await PlayAsync([".........", "....#....", "....#....", "....#....", "A...#...E"], radius, actions);
        var other = await PlayAsync([".........", "....#....", "....#E...", "....#.#..", "A...##..."], radius, actions);
        var visible = await PlayAsync([".........", "....#....", "....#....", "....#....", "A#..#...E"], radius, actions);

        Assert.HasCount(actions.Length, one);
        for (var step = 0; step < one.Count; step++)
        {
            Assert.AreSequenceEqual(one[step], other[step], $"Step {step}");
        }

        Assert.IsFalse(one[0].SequenceEqual(visible[0]));
    }

    /// <summary>
    /// Spec 0015, AC-3: the width of a map can be larger than 100, and then its number is above 1. The actor is in the last
    /// column of the widest map, so the right half of the window is outside.
    /// </summary>
    [TestMethod]
    [DataRow(100, 1f)]
    [DataRow(101, 1.01f)]
    [DataRow(150, 1.5f)]
    public async Task WindowAtTheRightEdgeOfAWideMapAndItsNumbers(int width, float number)
    {
        const int height = 100;
        var rows = Enumerable.Repeat(new string('.', width), height).ToArray();
        // The top row has Y 99. A block is on the left of the actor and one row lower, the exit two rows higher.
        rows[height - 1 - 50] = new string('.', width - 1) + "A";
        rows[height - 1 - 49] = new string('.', width - 2) + "#.";
        rows[height - 1 - 52] = new string('.', width - 1) + "E";

        var input = (await PlayAsync(rows, radius: 5, ActorAction.Stay))[0];

        Assert.AreSequenceEqual([(width - 1) / (float)width, 0.5f, number, 1, 1, 0], input[^OtherNumbers..]);
        var outside = "00000011111";
        var (cells, side) = ((input.Length - OtherNumbers) / 5, 11);
        for (var row = 0; row < side; row++)
        {
            Assert.AreEqual(row == 4 ? "00001011111" : outside, GetRow(0, row), $"Blocked, row {row}");
            Assert.AreEqual(row == 7 ? "00000100000" : "00000000000", GetRow(1, row), $"Exit, row {row}");
            Assert.AreEqual("11111", GetRow(2, row)[6..], $"Known, row {row}");
            Assert.AreEqual("11111", GetRow(3, row)[6..], $"Visible, row {row}");
            Assert.AreEqual(row == 5 ? "00000100000" : "00000000000", GetRow(4, row), $"Visited, row {row}");
        }

        // The own row and column are free, five cells far.
        Assert.AreEqual(new string('1', side), GetRow(3, 5));
        Assert.IsTrue(Enumerable.Range(0, side).All(row => GetRow(3, row)[5] == '1'));

        string GetRow(int group, int row) => string.Concat(input.Skip((group * cells) + (row * side)).Take(side));
    }

    /// <summary>Plays from the ready map and returns the input of every decision.</summary>
    /// <param name="actions">After the last one the episode is cut.</param>
    private async Task<IReadOnlyList<float[]>> PlayAsync(IReadOnlyList<string> rows, int radius, params ActorAction[] actions)
    {
        var evaluators = new ScriptedModel(radius, decision => decision < actions.Length ? actions[decision] : ActorAction.Stay);
        models.Next = evaluators;
        using var model = host.Services.GetRequiredService<ITrainedModelLoader>().Load(new TrainedModelFile([], radius, 1));
        await host.Services.GetRequiredService<IEpisodeRunner>().RunAsync(
            new EpisodeSetup
            {
                Seed = 1,
                InitialState = ToWorld(rows),
                MaxTurns = actions.Length,
                VisionRadius = radius,
                ActorBrain = BrainKind.TrainedModel,
                Model = model,
            },
            new Listener(),
            TestContext.CancellationToken);
        return [.. evaluators.Inputs.Take(actions.Length)];
    }

    private static VisionCase WithOneExit(VisionCase item)
    {
        var rows = item.Rows.Select(row => row.ToCharArray()).ToArray();
        var targets = item.Targets;
        foreach (var target in targets.Skip(1))
        {
            ref var sign = ref rows[item.Height - 1 - target.Y][target.X];
            sign = sign == 'E' ? '.' : '?';
        }

        if (targets.Count == 0 && Array.Find(rows, row => row.Contains('?')) is { } hidden)
        {
            hidden[Array.IndexOf(hidden, '?')] = 'e';
        }

        return item with { Rows = [.. rows.Select(row => new string(row))] };
    }

    /// <summary>The five numbers of a sign: blocked, exit, known, visible now, visited.</summary>
    private static float[] GetExpected(VisionCase item)
    {
        var (radius, actor) = (item.Radius, item.Actor);
        var cells = (from y in Enumerable.Range(actor.Y - radius, (2 * radius) + 1)
                     from x in Enumerable.Range(actor.X - radius, (2 * radius) + 1)
                     select GetNumbers(x, y)).ToArray();
        return
        [
            .. Enumerable.Range(0, 5).SelectMany(group => cells.Select(numbers => (float)(numbers[group] - '0'))),
            (float)actor.X / item.Width, (float)actor.Y / item.Height, item.Width / 100f, item.Height / 100f, 1, 0,
        ];

        string GetNumbers(int x, int y) => x < 0 || x >= item.Width || y < 0 || y >= item.Height
            ? "10110"
            : item.Rows[item.Height - 1 - y][x] switch
            {
                'A' => "00111",
                '.' => "00110",
                '#' => "10110",
                'E' => "01110",
                _ => "00000",
            };
    }

    private static WorldState ToWorld(IReadOnlyList<string> rows)
    {
        var cells = (from y in Enumerable.Range(0, rows.Count)
                     from x in Enumerable.Range(0, rows[0].Length)
                     select (Sign: rows[rows.Count - 1 - y][x], Position: new Position(x, y))).ToArray();
        return new WorldState(rows[0].Length, rows.Count,
        [
            new(GridObjectKind.Actor, 1, cells.Single(cell => cell.Sign == 'A').Position),
            new(GridObjectKind.Exit, 2, cells.Single(cell => cell.Sign is 'E' or 'e').Position),
            .. cells.Where(cell => cell.Sign is '#' or 'x')
                .Select((cell, index) => new GridObjectState(GridObjectKind.Block, 3 + index, cell.Position)),
        ]);
    }

    private static void AssertWindows(
        float[] input, string blocked, string exit, string known, string visible, string visited)
    {
        var cells = (input.Length - OtherNumbers) / 5;
        var side = (int)Math.Sqrt(cells);
        Assert.AreSequenceEqual(
            [blocked, exit, known, visible, visited],
            Enumerable.Range(0, 5).Select(group => string.Join(
                '/',
                input.Skip(group * cells).Take(cells).Chunk(side).Reverse().Select(row => string.Concat(row)))));
    }

    /// <summary>One Host for all episodes of a test.</summary>
    private sealed class Models : IModelEvaluatorFactory
    {
        public ScriptedModel Next { get; set; } = null!;

        public IModelEvaluator Load(byte[] onnx) => Next.Load(onnx);
    }

    private sealed class Listener : IEpisodeListener
    {
        public ValueTask OnStartedAsync(WorldState initialState) => ValueTask.CompletedTask;

        public ValueTask OnStepAsync(EpisodeStep episodeStep) => ValueTask.CompletedTask;
    }
}
