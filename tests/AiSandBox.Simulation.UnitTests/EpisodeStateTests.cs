using System.Text.Json;
using AiSandBox.SharedKernel;
using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.UnitTests;

/// <summary>What the caller and the brain get of the world. How worlds are written: <see cref="TextWorld"/>.</summary>
[TestClass]
public sealed class EpisodeStateTests
{
    private const long Seed = 5;

    public required TestContext TestContext { get; init; }

    [TestMethod]
    public async Task InitialStateAndChangesGiveTheStateAfterEveryStep()
    {
        var order = new List<string>();
        var decisions = new ScriptedDecisionService(
            ActorAction.Up, ActorAction.Up, ActorAction.Stay, ActorAction.Right, ActorAction.Right)
        {
            OnDecide = _ => order.Add("decision"),
        };
        var listener = new RecordingListener
        {
            OnStarted = () => order.Add("start"),
            OnStep = step => order.Add($"step {step.Number}"),
        };

        await RunAsync(decisions, "..E/A#.", listener);

        string[] expectedOrder =
        [
            "start", "decision", "step 1", "decision", "step 2", "decision", "step 3", "decision", "step 4", "decision", "step 5",
        ];
        CollectionAssert.AreEqual(expectedOrder, order);
        string[] states = ["..E/A#.", "A.E/.#.", "A.E/.#.", "A.E/.#.", ".AE/.#.", "..X/.#."];
        AssertStates(states, listener.InitialStates.Single(), listener.Steps);
        // The brain sees the state before each step.
        CollectionAssert.AreEqual(states[..^1], decisions.Observations.Select(TextWorld.Draw).ToArray());

        var restoredSteps = ReadBack(listener.Steps);
        AssertStates(states, ReadBack(listener.InitialStates.Single()), restoredSteps);
        CollectionAssert.AreEqual(
            listener.Steps.Select(TextWorld.Describe).ToArray(), restoredSteps.Select(TextWorld.Describe).ToArray());
    }

    [TestMethod]
    public async Task EpisodeFromAStateInTheMiddleOfATurnStartsFresh()
    {
        var finished = new RecordingListener();
        var script = new[] { ActorAction.Up, ActorAction.Up, ActorAction.Right, ActorAction.Right };
        await RunAsync(new ScriptedDecisionService(script), "..E/A#.", finished);
        // After step 2 of 3 of the first turn, which was blocked.
        var state = finished.Steps.Take(2).Aggregate(finished.InitialStates.Single(), TextWorld.Apply);
        var decisions = new ScriptedDecisionService(ActorAction.Up, ActorAction.Right, ActorAction.Right);
        var listener = new RecordingListener();

        var result = await RunAsync(decisions, state, listener);

        Assert.AreEqual("A.E/.#.", TextWorld.Draw(decisions.Observations[0]));
        Assert.AreEqual(3, decisions.Observations[0].StepsLeftInTurn);
        Assert.IsNull(decisions.Observations[0].PreviousResult);
        Assert.HasCount(1, decisions.Setups);
        Assert.AreEqual("1 1 actor 1 Up Blocked", TextWorld.Describe(listener.Steps[0]));
        Assert.AreEqual(new EpisodeResult(EpisodeOutcome.ExitReached, 1, 3, 1, Seed, 2), result);
    }

    [TestMethod]
    public async Task GeneratedMapDoesNotDependOnTheBrain()
    {
        var setup = new EpisodeSetup { Seed = Seed, Map = new MapSettings(), MaxTurns = 1 };
        var random = new Pcg32((ulong)Seed, sequence: 1);
        var numbers = 0;
        var drawing = new ScriptedDecisionService(ActorAction.Up, ActorAction.Stay)
        {
            OnDecide = _ =>
            {
                for (var count = 0; count < 1000; count++)
                {
                    random.Next(5);
                    numbers++;
                }
            },
        };
        var first = new RecordingListener();
        var second = new RecordingListener();

        await Episodes.RunAsync(new ScriptedDecisionService(ActorAction.Stay), setup, first, TestContext.CancellationToken);
        await Episodes.RunAsync(drawing, setup, second, TestContext.CancellationToken);

        Assert.AreEqual(2000, numbers);
        Assert.AreEqual(
            TextWorld.Describe(first.InitialStates.Single()), TextWorld.Describe(second.InitialStates.Single()));
    }

    [TestMethod]
    public async Task WhatWasGivenAtTheFirstStepDoesNotChangeLater()
    {
        object[] kept = [];
        var before = "";
        ScriptedDecisionService? decisions = null;
        var listener = new RecordingListener
        {
            OnStep = step =>
            {
                if (step.Number == 1)
                {
                    kept = [decisions!.Observations[0], decisions.Setups[0], step];
                    before = Serialize(kept);
                }
            },
        };
        decisions = new ScriptedDecisionService(ActorAction.Up, ActorAction.Up, ActorAction.Right, ActorAction.Right);
        var state = TextWorld.Parse("..E/A#.");

        await RunAsync(decisions, state, listener);

        Assert.HasCount(4, listener.Steps);
        Assert.AreNotEqual("", before);
        Assert.AreEqual(before, Serialize(kept));
        Assert.AreEqual("..E/A#.", TextWorld.Draw(decisions.Observations[0]));
        Assert.AreEqual(TextWorld.Describe(TextWorld.Parse("..E/A#.")), TextWorld.Describe(listener.InitialStates.Single()));
        Assert.AreEqual(TextWorld.Describe(TextWorld.Parse("..E/A#.")), TextWorld.Describe(state));
    }

    /// <summary>The caller can go on using its own list: the episode has a copy.</summary>
    [TestMethod]
    public async Task EpisodeDoesNotSeeLaterChangesOfTheCallersList()
    {
        var objects = TextWorld.Parse("..E/A#.").Objects.ToList();
        var listener = new RecordingListener { OnStarted = objects.Clear };
        var decisions = new ScriptedDecisionService(ActorAction.Right, ActorAction.Stay);

        await Episodes.RunAsync(
            decisions,
            new EpisodeSetup { Seed = Seed, InitialState = new WorldState(3, 2, objects), MaxTurns = 1, VisionRadius = EpisodeLimits.WholeMapVision },
            listener,
            TestContext.CancellationToken);

        Assert.IsEmpty(objects);
        Assert.AreEqual(TextWorld.Describe(TextWorld.Parse("..E/A#.")), TextWorld.Describe(listener.InitialStates.Single()));
        Assert.AreEqual("..E/A#.", TextWorld.Draw(decisions.Observations[1]));
    }

    [TestMethod]
    public async Task TwoEpisodesFromOneReadyStateDoNotInfluenceEachOther()
    {
        ActorAction[] firstScript = [ActorAction.Up, ActorAction.Right, ActorAction.Right];
        ActorAction[] secondScript = [ActorAction.Right, ActorAction.Up, ActorAction.Up, ActorAction.Right, ActorAction.Right];
        var state = TextWorld.Parse("..E/A#.");
        var firstAlone = new RecordingListener();
        var secondAlone = new RecordingListener();
        var firstResult = await RunAsync(new ScriptedDecisionService(firstScript), state, firstAlone);
        var secondResult = await RunAsync(new ScriptedDecisionService(secondScript), state, secondAlone);
        var first = new RecordingListener();
        var second = new RecordingListener();
        var firstDecisions = new HeldDecisionService();
        var secondDecisions = new HeldDecisionService();

        var firstRun = RunAsync(firstDecisions, state, first);
        var secondRun = RunAsync(secondDecisions, state, second);
        // Step by step in turns, so both episodes are always in the middle.
        for (var index = 0; index < secondScript.Length; index++)
        {
            if (index < firstScript.Length)
            {
                (await firstDecisions.NextAsync(TestContext.CancellationToken)).Give(firstScript[index]);
            }

            (await secondDecisions.NextAsync(TestContext.CancellationToken)).Give(secondScript[index]);
        }

        Assert.AreEqual(firstResult, await firstRun);
        Assert.AreEqual(secondResult, await secondRun);
        Assert.AreEqual(Serialize(firstAlone.InitialStates, firstAlone.Steps), Serialize(first.InitialStates, first.Steps));
        Assert.AreEqual(Serialize(secondAlone.InitialStates, secondAlone.Steps), Serialize(second.InitialStates, second.Steps));
        Assert.AreEqual(TextWorld.Describe(TextWorld.Parse("..E/A#.")), TextWorld.Describe(state));
    }

    [TestMethod]
    public async Task SessionGetsActorsBrainsSeedRadiusAndSpeedButNotTheMap()
    {
        // Ids that generation would not give, in another order.
        var state = new WorldState(3, 2,
        [
            new(GridObjectKind.Block, 1, new(1, 0)),
            new(GridObjectKind.Exit, 9, new(2, 1)),
            new(GridObjectKind.Actor, 7, new(0, 0)),
        ]);
        var decisions = new ScriptedDecisionService(ActorAction.Up, ActorAction.Stay);
        var listener = new RecordingListener();

        await Episodes.RunAsync(
            decisions,
            new EpisodeSetup { Seed = Seed, InitialState = state, MaxTurns = 1, VisionRadius = 4, ActorSpeed = 2 },
            listener,
            TestContext.CancellationToken);

        Assert.AreEqual(
            """{"Seed":5,"Actors":[{"Id":{"Value":7},"Side":1,"Brain":1,"Speed":2,"VisionRadius":4}],"WithProbabilities":false}""",
            Serialize(decisions.Setups.Single()));
        Assert.AreEqual("1 1 actor 7 Up Moved 7 to (0, 1)", TextWorld.Describe(listener.Steps[0]));
        Assert.AreEqual(new ActorId(7), decisions.Observations[0].ActorId);
    }

    [TestMethod]
    public async Task ObservationOfTheWholeMapListsEveryCellWithItsObjects()
    {
        var decisions = new ScriptedDecisionService(ActorAction.Up, ActorAction.Stay);

        await RunAsync(decisions, "..E/A#.", new RecordingListener(), maxTurns: 1);

        var first = decisions.Observations[0];
        Assert.AreEqual((3, 2), (first.GridWidth, first.GridHeight));
        Assert.HasCount(6, first.VisibleCells);
        var cells = first.VisibleCells.ToDictionary(cell => cell.Position, cell => cell.Objects.ToArray());
        CollectionAssert.AreEqual(Objects(new(GridObjectKind.Actor, Transparent: true, Passable: false, new ActorId(1))), cells[new(0, 0)]);
        CollectionAssert.AreEqual(Objects(new(GridObjectKind.Block, Transparent: false, Passable: false)), cells[new(1, 0)]);
        CollectionAssert.AreEqual(Objects(new(GridObjectKind.Exit, Transparent: true, Passable: true)), cells[new(2, 1)]);
        foreach (var empty in new Position[] { new(2, 0), new(0, 1), new(1, 1) })
        {
            Assert.IsEmpty(cells[empty]);
        }

        // The cell that the actor has left is listed too.
        Assert.AreEqual("A.E/.#.", TextWorld.Draw(decisions.Observations[1]));

        static VisibleObject[] Objects(VisibleObject item) => [item];
    }

    /// <summary>First read after the end, so what the actor saw then must not depend on where it is now.</summary>
    [TestMethod]
    public async Task ObservationListsOnlyWhatWasVisibleAtItsStepAlsoWhenItIsReadLater()
    {
        var decisions = new ScriptedDecisionService(ActorAction.Down, ActorAction.Right, ActorAction.UpRight);

        await Episodes.RunAsync(
            decisions,
            new EpisodeSetup { Seed = Seed, InitialState = TextWorld.Parse("A#E/...") },
            new RecordingListener(),
            TestContext.CancellationToken);

        // At first the exit is behind the block.
        Position[] first = [new(0, 0), new(1, 0), new(2, 0), new(0, 1), new(1, 1)];
        Position[] second = [.. first, new(2, 1)];
        for (var read = 0; read < 2; read++)
        {
            AssertCells(first, decisions.Observations[0].VisibleCells);
            AssertCells(second, decisions.Observations[1].VisibleCells);
            Assert.IsFalse(decisions.Observations[0].VisibleCells.Any(HasExit));
            Assert.IsTrue(decisions.Observations[1].VisibleCells.Any(HasExit));
        }

        static bool HasExit(VisibleCell cell) => cell.Objects.Any(item => item.Kind == GridObjectKind.Exit);

        static void AssertCells(Position[] expected, IReadOnlyList<VisibleCell> cells)
        {
            Assert.AreSequenceEqual(expected, cells.Select(cell => cell.Position));
            Assert.AreSequenceEqual(expected, Enumerable.Range(0, cells.Count).Select(index => cells[index].Position));
        }
    }

    private Task<EpisodeResult> RunAsync(
        IDecisionService decisions, string world, IEpisodeListener listener, int maxTurns = 200) =>
        RunAsync(decisions, TextWorld.Parse(world), listener, maxTurns);

    private Task<EpisodeResult> RunAsync(
        IDecisionService decisions, WorldState state, IEpisodeListener listener, int maxTurns = 200) =>
        Episodes.RunAsync(
            decisions,
            new EpisodeSetup { Seed = Seed, InitialState = state, MaxTurns = maxTurns, VisionRadius = EpisodeLimits.WholeMapVision },
            listener,
            TestContext.CancellationToken);

    /// <param name="expected">The initial state and the state after each step, written by hand.</param>
    private static void AssertStates(string[] expected, WorldState initialState, IReadOnlyList<EpisodeStep> steps)
    {
        List<WorldState> states = [initialState];
        foreach (var step in steps)
        {
            states.Add(TextWorld.Apply(states[^1], step));
        }

        CollectionAssert.AreEqual(
            expected.Select(text => TextWorld.Describe(TextWorld.Parse(text))).ToArray(),
            states.Select(TextWorld.Describe).ToArray());
    }

    private static T ReadBack<T>(T value) => JsonSerializer.Deserialize<T>(JsonSerializer.Serialize(value))!;

    private static string Serialize(params object[] values) =>
        values is [var single] ? JsonSerializer.Serialize(single) : JsonSerializer.Serialize(values);
}
