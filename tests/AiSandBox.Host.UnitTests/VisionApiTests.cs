using System.Net;
using System.Text.Json;
using AiSandBox.SharedKernel;
using AiSandBox.Simulation.Contracts;
using Microsoft.Extensions.DependencyInjection;
using static AiSandBox.Host.UnitTests.SeriesApi;

namespace AiSandBox.Host.UnitTests;

/// <summary>Spec 0009: the vision radius in the requests, and what the actor sees in the answers, read from the raw JSON.</summary>
[TestClass]
public sealed class VisionApiTests
{
    private static readonly TimeSpan WaitLimit = TimeSpan.FromSeconds(30);

    public required TestContext TestContext { get; init; }

    [TestMethod]
    [DataRow("-1", -1)]
    [DataRow("0", 0)]
    [DataRow("1", 1)]
    [DataRow("100", 100)]
    [DataRow("null", 5)]
    [DataRow(null, 5)]
    public async Task RadiusIsTakenByEveryStart(string? sent, int radius)
    {
        var presets = new Presets();
        await using var host = new SeriesApi(services => services.AddSingleton<ISavePreset>(presets));
        var field = sent is null ? "" : $",\"visionRadius\":{sent}";

        var started = await SendAsync(host, "/api/live-runs", $$"""{"seed":1{{field}}}""");
        var liveRun = await GetAsync(host, $"/api/live-runs/{started.GetProperty("id").GetString()}");
        await SendAsync(host, "/api/series", $$"""{"episodes":1{{field}}}""");
        var preset = await SendAsync(host, "/api/presets", $$"""{"name":"x"{{field}}}""");

        Assert.AreEqual(radius, liveRun.GetProperty("visionRadius").GetInt32());
        Assert.AreEqual(radius, host.Commands.Started?.Settings.VisionRadius);
        Assert.AreEqual(radius, preset.GetProperty("visionRadius").GetInt32());
        Assert.AreEqual(radius, presets.Saved?.VisionRadius);
    }

    /// <summary>
    /// The seed is the one whose first episode has the seed -398, see <see cref="EpisodeTests"/>. Its map, with what the actor sees with radius 2 in its last cell, the exit:
    /// <code>
    /// # # # . E      ? ? # . A
    /// A # . . .      ? ? ? . .
    /// . . . . .      ? ? ? ? .
    /// . # # # .      ? ? ? ? ?
    /// </code>
    /// </summary>
    [TestMethod]
    [DataRow(2, "1: 4-4; 2: 3-4; 3: 2-4")]
    [DataRow(0, "3: 4-4")]
    [DataRow(-1, null)]
    public async Task LiveRunHasWhatTheBrainGetsNext(int radius, string? last)
    {
        var brain = new Brain(
            ActorAction.Right, ActorAction.Down, ActorAction.Stay, ActorAction.Right, ActorAction.UpRight, ActorAction.Right,
            ActorAction.UpRight);
        await using var host = new SeriesApi(services => services.AddSingleton<IDecisionService>(brain));
        var started = await SendAsync(
            host,
            "/api/live-runs",
            $$"""{"width":5,"height":4,"blockSharePercent":40,"seed":7831218115952710963,"visionRadius":{{radius}}}""");
        var path = $"/api/live-runs/{started.GetProperty("id").GetString()}";
        await WaitForEndAsync(host, path);

        // Before each step, and by hand after the last one.
        string?[] expected = [.. brain.Seen.Select(cells => radius == -1 ? null : Describe(cells)), last];
        Assert.HasCount(8, expected);
        Assert.AreEqual(radius == -1, brain.Seen.All(cells => cells.Count == 20));
        var steps = (await GetAsync(host, $"{path}/steps")).GetProperty("items").EnumerateArray().ToArray();
        Assert.AreSequenceEqual(expected[1..], steps.Select(step => Describe(step.GetProperty("visible"))));

        // The same as a union, without the code of the program. What is new in a step was not there after the one before.
        var seen = new HashSet<Position>(brain.Seen[0]);
        for (var step = 1; step < brain.Seen.Count; step++)
        {
            HashSet<Position> added = [.. brain.Seen[step].Except(seen)];
            seen.UnionWith(added);
            Assert.AreEqual(radius == -1 ? null : Describe(added), Describe(steps[step - 1].GetProperty("newlySeen")));
            var explored = (await GetAsync(host, $"{path}/state?step={step}")).GetProperty("explored");
            Assert.AreEqual(radius == -1 ? null : Describe(seen), Describe(explored), $"State {step}");
        }

        Assert.AreEqual("blocked", steps[0].GetProperty("result").GetString());
        for (var step = 0; step < expected.Length; step++)
        {
            var state = await GetAsync(host, $"{path}/state?step={step}");
            Assert.AreEqual(expected[step], Describe(state.GetProperty("visible")), $"State {step}");
            if (step == 0)
            {
                Assert.AreEqual(expected[0], Describe(state.GetProperty("explored")));
            }
        }
    }

    /// <summary>
    /// The recording of every picture, also of those that no episode could start from: only the recording itself is not real.
    /// </summary>
    [TestMethod]
    public async Task RunsOfEveryCaseAreThoseOfThePicture()
    {
        var recordings = new Recordings();
        await using var host = new SeriesApi(services => services.AddSingleton<IGetRecording>(recordings));
        for (var episode = 1; episode <= VisionCases.All.Count; episode++)
        {
            var vision = VisionCases.All[episode - 1];
            var expected = string.Join("; ", vision.Runs.Select(run => $"{run.Y}: {run.From}-{run.To}"));

            var path = $"/api/series/1/recordings/{episode}";
            var state = await GetAsync(host, $"{path}/state?step=0");
            var step = (await GetAsync(host, $"{path}/steps")).GetProperty("items").EnumerateArray().Single();

            Assert.AreEqual(expected, Describe(state.GetProperty("visible")), vision.Name);
            Assert.AreEqual(expected, Describe(step.GetProperty("visible")), vision.Name);
            Assert.AreEqual(expected, Describe(state.GetProperty("explored")), vision.Name);
            Assert.AreEqual("", Describe(step.GetProperty("newlySeen")), vision.Name);
        }
    }

    [TestMethod]
    [DataRow("null")]
    [DataRow("[]")]
    [DataRow("""[{"y":0,"from":0,"to":0}]""")]
    [DataRow("\"nonsense\"")]
    public async Task VisibleCellsInTheMapOfARequestChangeNothing(string visible)
    {
        await using var host = new SeriesApi();
        const string map = """
            {"width":3,"height":1,"objects":[{"id":1,"kind":"actor","x":0,"y":0},{"id":2,"kind":"exit","x":2,"y":0}]}
            """;

        await SendAsync(host, "/api/series", $$"""{"episodes":1,"seed":1,"map":{{map}}}""");
        var without = host.Commands.Started!;
        await SendAsync(
            host, "/api/series", $$$"""{"episodes":1,"seed":1,"map":{{{map.Trim()[..^1]}}},"visible":{{{visible}}}}}""");
        var with = host.Commands.Started!;

        Assert.AreNotSame(without, with);
        Assert.AreEqual(without with { Map = null }, with with { Map = null });
        Assert.AreEqual((without.Map!.Width, without.Map.Height), (with.Map!.Width, with.Map.Height));
        Assert.AreSequenceEqual(without.Map.Objects, with.Map.Objects);
    }

    private async Task<JsonElement> SendAsync(SeriesApi host, string path, string body)
    {
        using var response = await host.SendAsync(HttpMethod.Post, path, Json(body), TestContext.CancellationToken);
        var text = await response.Content.ReadAsStringAsync(TestContext.CancellationToken);
        Assert.AreEqual(HttpStatusCode.Created, response.StatusCode, text);
        return JsonElement.Parse(text);
    }

    private async Task<JsonElement> GetAsync(SeriesApi host, string path) =>
        JsonElement.Parse(await host.GetAsync(path, TestContext.CancellationToken));

    private async Task WaitForEndAsync(SeriesApi host, string path)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(TestContext.CancellationToken);
        limit.CancelAfter(WaitLimit);
        while ((await GetAsync(host, path)).GetProperty("state").GetString() is var state && state != "Completed")
        {
            Assert.AreEqual("Running", state);
            await Task.Delay(TimeSpan.FromMilliseconds(5), limit.Token);
        }
    }

    /// <summary>The runs as they are written, null for the whole map. Fails when a run has other fields.</summary>
    private static string? Describe(JsonElement visible)
    {
        if (visible.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        return string.Join("; ", visible.EnumerateArray().Select(run =>
        {
            Assert.AreSequenceEqual(["y", "from", "to"], run.EnumerateObject().Select(field => field.Name));
            return $"{run.GetProperty("y").GetInt32()}: {run.GetProperty("from").GetInt32()}-{run.GetProperty("to").GetInt32()}";
        }));
    }

    /// <summary>The runs of these cells, made here: by row and column, neighbours joined.</summary>
    private static string Describe(HashSet<Position> cells) => string.Join("; ",
        from cell in cells
        where !cells.Contains(new Position(cell.X - 1, cell.Y))
        orderby cell.Y, cell.X
        select $"{cell.Y}: {cell.X}-{Enumerable.Range(cell.X, 101).First(x => !cells.Contains(new Position(x + 1, cell.Y)))}");

    /// <summary>Plays its script and notes what it gets.</summary>
    private sealed class Brain(params ActorAction[] script) : IDecisionService, IEpisodeDecisions
    {
        public List<HashSet<Position>> Seen { get; } = [];

        public IEpisodeDecisions StartEpisode(DecisionSetup setup) => this;

        public ValueTask<IReadOnlyList<ActorDecision>> DecideAsync(
            IReadOnlyList<Observation> observations, CancellationToken cancellationToken)
        {
            Seen.Add([.. observations.Single().VisibleCells.Select(cell => cell.Position)]);
            return ValueTask.FromResult<IReadOnlyList<ActorDecision>>(
                [new ActorDecision(observations.Single().ActorId, script[Seen.Count - 1])]);
        }
    }

    private sealed class Presets : ISavePreset
    {
        public PresetSettings? Saved { get; private set; }

        public Task<AddedPreset> ExecuteAsync(
            string name,
            PresetSettings settings,
            bool useRadiusOfModel,
            bool useRadiusOfEnemyModel,
            CancellationToken cancellationToken)
        {
            Saved = settings;
            return Task.FromResult(new AddedPreset(5, settings, null));
        }
    }

    /// <summary>The episode with the number of a picture, from 1. The actor stays in its cell.</summary>
    private sealed class Recordings : IGetRecording
    {
        public Task<Recording> ExecuteAsync(long seriesId, int episode, CancellationToken cancellationToken)
        {
            var vision = VisionCases.All[episode - 1];
            var state = new WorldState(vision.Width, vision.Height,
            [
                .. vision.Blocks.Select((cell, index) => new GridObjectState(GridObjectKind.Block, 100 + index, cell)),
                .. vision.Targets.Select((cell, index) => new GridObjectState(GridObjectKind.Exit, 2 + index, cell)),
                new(GridObjectKind.Actor, 1, vision.Actor),
            ]);
            return Task.FromResult(new Recording(
                new RecordingSummary(episode, EpisodeOutcome.TurnLimitReached, null, 1, 1, 1, 0, 1, 1, default),
                vision.Radius,
                EnemyVisionRadius: 5,
                BrainKind.Random,
                BrainKind.Random,
                state,
                [new EpisodeStep(1, 1, new ActorId(1), ActorAction.Stay, StepResult.Stayed, [])]));
        }
    }
}
