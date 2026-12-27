using System.Collections.Concurrent;
using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using AiSandBox.Api.Dtos;
using AiSandBox.Simulation.Contracts;
using Microsoft.Extensions.DependencyInjection;

namespace AiSandBox.IntegrationTests;

/// <summary>The steps of a saved recording in pieces: from memory, but never after its deletion.</summary>
[TestClass]
[DoNotParallelize]
public sealed class RecordingViewingTests
{
    private static PostgresServer server = null!;

    public required TestContext TestContext { get; init; }

    [ClassInitialize]
    public static async Task StartServer(TestContext context) =>
        server = await PostgresServer.StartAsync(context.CancellationToken, canBeStopped: true);

    [ClassCleanup]
    public static async Task RemoveServer()
    {
        if (server is not null)
        {
            await server.DisposeAsync();
        }
    }

    [TestMethod]
    public async Task StepsAndStatesOfALongRecordingAreThoseOfTheWalk()
    {
        const int total = 600;
        await using var scenario = await SeriesScenario.StartAsync(server, TestContext.CancellationToken);
        var walk = new Walk(total);
        var path = $"/series/{await InsertAsync(scenario, walk)}/recordings/1";

        foreach (var step in new[] { 0, 1, 99, 100, 101, 300, 599, 600 })
        {
            var map = await scenario.ReadAsync<MapDto>($"{path}/state?step={step}");
            Assert.AreEqual((Walk.Width, Walk.Height), (map.Width, map.Height));
            Assert.AreEqual(walk.Describe(step), Describe(map), $"Step {step}");
        }

        foreach (var (query, first, count) in new[]
        {
            ("", 1, 100), ("?from=1&take=1", 1, 1), ("?from=600&take=100", 600, 1), ("?from=601&take=1", 601, 0),
            ("?from=2147483647&take=100", 601, 0), ("?from=550&take=100", 550, 51), ("?from=250&take=100", 250, 100),
        })
        {
            var page = await scenario.ReadAsync<PagedListDto<ViewedStepDto>>($"{path}/steps{query}");
            Assert.AreEqual(total, page.Total, query);
            Assert.AreSequenceEqual(
                Enumerable.Range(first, count).Select(walk.DescribeStep), page.Items.Select(DescribeStep), query);
        }

        foreach (var (query, status, code) in new[]
        {
            ("state?step=601", HttpStatusCode.NotFound, "RecordingStepNotFound"),
            ("state?step=-1", HttpStatusCode.BadRequest, "ValidationFailed"),
            ("state", HttpStatusCode.BadRequest, "ValidationFailed"),
            ("steps?take=0", HttpStatusCode.BadRequest, "ValidationFailed"),
            ("steps?take=101", HttpStatusCode.BadRequest, "ValidationFailed"),
            ("steps?from=0", HttpStatusCode.BadRequest, "ValidationFailed"),
        })
        {
            Assert.AreEqual(
                (status, code), await scenario.SendForCodeAsync(HttpMethod.Get, $"{path["/series".Length..]}/{query}"), query);
        }
    }

    /// <summary>
    /// AC-8 of spec 0010: recordings from before that feature. With the radius 1 the actor sees its own cell and the four beside
    /// it, so the cells are found here without the engine. The ways are read by hand from the files.
    /// </summary>
    [TestMethod]
    [DataRow(1, "recording-v1.json", new[] { 0, 1, 0, 1, 0, 2, 0, 1, 0, 0, 0, 0, 1, 0, 0, 0, 1, 0, 2, 0, 2, 1, 3, 1 })]
    [DataRow(2, "recording-v2.json", new[] { 1, 1, 1, 1, 0, 2, 0, 2, 1, 1, 1, 1, 2, 2, 1, 1, 1, 1, 2, 1, 3, 2 })]
    public async Task ExploredCellsOfAnOldRecordingAreAnsweredAndItsBodyIsUnchanged(int version, string file, int[] way)
    {
        const string saved = "SELECT format_version || ' ' || saved || ' ' || body::text FROM simulation.recordings";
        await using var scenario = await SeriesScenario.StartAsync(server, TestContext.CancellationToken);
        var id = await SavedRows.InsertSeriesAsync(
            scenario, [new ResultRow(true, 4, (way.Length / 2) - 1, 1, 5)], recordingMaximum: 100);
        await scenario.ExecuteAsync(
            $"""
            UPDATE simulation.series SET vision_radius = 1;
            INSERT INTO simulation.recordings (series_id, number, format_version, saved, body)
            VALUES ({id}, 1, {version}, '2026-12-22 10:00:00+00', '{SavedRows.ReadFixture(file)}')
            """);
        var before = await scenario.QueryAsync(saved);
        var path = $"/series/{id}/recordings/1";

        var steps = (await scenario.ReadAsync<PagedListDto<ViewedStepDto>>($"{path}/steps")).Items;
        Assert.HasCount((way.Length / 2) - 1, steps);
        var seen = new HashSet<(int X, int Y)>();
        for (var step = 0; step <= steps.Count; step++)
        {
            var (x, y) = (way[2 * step], way[(2 * step) + 1]);
            HashSet<(int X, int Y)> added =
            [
                .. new (int X, int Y)[] { (x, y), (x - 1, y), (x + 1, y), (x, y - 1), (x, y + 1) }
                    .Where(cell => cell is { X: >= 0 and < 4, Y: >= 0 and < 3 } && seen.Add(cell)),
            ];
            var map = await scenario.ReadAsync<ViewedMapDto>($"{path}/state?step={step}");
            Assert.AreEqual((x, y), map.Objects.Where(item => item.Kind == "actor").Select(item => (item.X!.Value, item.Y!.Value)).Single());
            Assert.IsTrue(seen.SetEquals(GetCells(map.Explored)), $"State {step}");
            if (step > 0)
            {
                Assert.IsTrue(added.SetEquals(GetCells(steps[step - 1].NewlySeen)), $"Step {step}");
            }
        }

        Assert.AreSequenceEqual(before, await scenario.QueryAsync(saved));

        static IEnumerable<(int X, int Y)> GetCells(IReadOnlyList<CellRunDto>? runs) =>
            runs!.SelectMany(run => Enumerable.Range(run.From, run.To - run.From + 1).Select(column => (column, run.Y)));
    }

    [TestMethod]
    public async Task RecordingIsReadOnceAndNotAfterADeletionOrACancel()
    {
        var reads = new RecordingReads();
        await using var scenario = await SeriesScenario.StartAsync(
            server, TestContext.CancellationToken, configure: reads.Register);
        var walk = new Walk(150);
        var id = await InsertAsync(scenario, walk);
        var other = await InsertAsync(scenario, walk);

        // Many first readers at the same time.
        Assert.IsTrue((await Task.WhenAll(Enumerable.Range(0, 10).Select(step => GetStateAsync(id, step))))
            .Select((answer, step) => answer.Text == walk.Describe(step)).All(equal => equal));
        for (var from = 1; from <= 150; from += 10)
        {
            Assert.AreEqual(
                150, (await scenario.ReadAsync<PagedListDto<ViewedStepDto>>($"/series/{id}/recordings/1/steps?from={from}")).Total);
        }

        Assert.AreSequenceEqual([(id, 1)], reads.All);

        // Without the row it can only come from memory.
        await scenario.ExecuteAsync("DELETE FROM simulation.recordings");
        Assert.AreEqual((HttpStatusCode.OK, null, walk.Describe(150)), await GetStateAsync(id, 150));
        Assert.HasCount(1, reads.All);

        await InsertRecordingAsync(scenario, id, walk);
        await InsertRecordingAsync(scenario, other, walk);
        Assert.AreEqual(HttpStatusCode.NoContent, await scenario.SendAsync(HttpMethod.Delete, $"/{id}/recordings"));
        Assert.AreEqual((HttpStatusCode.NotFound, "RecordingNotFound", null), await GetStateAsync(id, 0));
        Assert.AreEqual(
            (HttpStatusCode.NotFound, "RecordingNotFound"),
            await scenario.SendForCodeAsync(HttpMethod.Get, $"/{id}/recordings/1/steps"));

        Assert.AreEqual((HttpStatusCode.OK, null, walk.Describe(7)), await GetStateAsync(other, 7));
        Assert.AreEqual(HttpStatusCode.NoContent, await scenario.SendAsync(HttpMethod.Delete, $"/{other}"));
        Assert.AreEqual((HttpStatusCode.NotFound, "SeriesNotFound", null), await GetStateAsync(other, 7));
        Assert.AreEqual(
            (HttpStatusCode.NotFound, "SeriesNotFound"),
            await scenario.SendForCodeAsync(HttpMethod.Get, $"/{other}/recordings/1/steps"));

        Task<(HttpStatusCode Status, string? Code, string? Text)> GetStateAsync(long series, int step) =>
            RecordingViewingTests.GetStateAsync(scenario, series, step);
    }

    /// <summary>The reader has the recording from the database, then it is deleted, and only then the reader goes on.</summary>
    [TestMethod]
    [DataRow("/recordings", "RecordingNotFound")]
    [DataRow("", "SeriesNotFound")]
    public async Task DeletionWhileTheRecordingIsReadIsNotForgotten(string deleted, string code)
    {
        var reads = new RecordingReads();
        await using var scenario = await SeriesScenario.StartAsync(
            server, TestContext.CancellationToken, configure: reads.Register);
        var id = await InsertAsync(scenario, new Walk(20));
        var hold = reads.HoldNext();

        var early = Enumerable.Range(0, 3).Select(step => GetStateAsync(scenario, id, step)).ToArray();
        await hold.HasRead.WaitAsync(TimeSpan.FromSeconds(60), TestContext.CancellationToken);
        Assert.AreEqual(HttpStatusCode.NoContent, await scenario.SendAsync(HttpMethod.Delete, $"/{id}{deleted}"));

        // Whoever comes now does not wait for the old read.
        Assert.AreEqual((HttpStatusCode.NotFound, code, null), await GetStateAsync(scenario, id, 0));
        Assert.IsFalse(early.Any(reader => reader.IsCompleted));
        hold.Release();
        foreach (var reader in early)
        {
            Assert.AreEqual((HttpStatusCode.NotFound, code, null), await reader);
        }

        Assert.AreEqual((HttpStatusCode.NotFound, code, null), await GetStateAsync(scenario, id, 0));
    }

    /// <summary>Without any hold: whatever the readers got during it, after the deletion there is nothing.</summary>
    [TestMethod]
    public async Task DeletionWinsAgainstManyReaders()
    {
        await using var scenario = await SeriesScenario.StartAsync(server, TestContext.CancellationToken);
        var walk = new Walk(300);
        for (var round = 0; round < 20; round++)
        {
            var id = await InsertAsync(scenario, walk);
            var readers = Enumerable.Range(0, 8).Select(step => GetStateAsync(scenario, id, step)).ToArray();
            var deletion = await scenario.SendAsync(HttpMethod.Delete, round % 2 == 0 ? $"/{id}/recordings" : $"/{id}");
            var after = await GetStateAsync(scenario, id, 0);

            Assert.AreEqual(HttpStatusCode.NoContent, deletion);
            Assert.AreEqual(HttpStatusCode.NotFound, after.Status, $"Round {round}");
            foreach (var (answer, step) in (await Task.WhenAll(readers)).Select((answer, step) => (answer, step)))
            {
                Assert.IsTrue(
                    answer.Status == HttpStatusCode.NotFound || answer.Text == walk.Describe(step), $"Round {round}: {answer}");
            }
        }
    }

    [TestMethod]
    public async Task RecordingInMemoryIsReadableWithoutTheDatabase()
    {
        await using var scenario = await SeriesScenario.StartAsync(server, TestContext.CancellationToken);
        var walk = new Walk(120);
        var id = await InsertAsync(scenario, walk);
        var other = await InsertAsync(scenario, walk);
        Assert.AreEqual((HttpStatusCode.OK, null, walk.Describe(0)), await GetStateAsync(scenario, id, 0));

        await server.StopAsync(TestContext.CancellationToken);
        try
        {
            Assert.AreEqual((HttpStatusCode.OK, null, walk.Describe(120)), await GetStateAsync(scenario, id, 120));
            var page = await scenario.ReadAsync<PagedListDto<ViewedStepDto>>($"/series/{id}/recordings/1/steps?from=101");
            Assert.AreSequenceEqual(
                Enumerable.Range(101, 20).Select(walk.DescribeStep), page.Items.Select(DescribeStep));

            // Another one takes its place only when it can be read; that needs the database.
            Assert.AreEqual(
                (HttpStatusCode.ServiceUnavailable, "DatabaseNotReady", null), await GetStateAsync(scenario, other, 0));
        }
        finally
        {
            await server.StartAgainAsync(TestContext.CancellationToken);
        }
    }

    /// <summary>
    /// A page and its total are one moment: while series and recordings come and go, a page with everything always has as
    /// many items as its total says.
    /// </summary>
    [TestMethod]
    public async Task ItemsAndTotalAreFromTheSameMoment()
    {
        await using var scenario = await SeriesScenario.StartAsync(server, TestContext.CancellationToken);
        var walk = new Walk(1);
        var id = await InsertAsync(scenario, walk);
        await SavedRows.InsertResultsAsync(
            scenario, id, 2, [.. Enumerable.Repeat(new ResultRow(false, 1, 1, 0, 5), 40)]);
        using var done = new CancellationTokenSource();
        var changes = Task.Run(
            async () =>
            {
                while (!done.IsCancellationRequested)
                {
                    await scenario.ExecuteAsync(
                        $"""
                        INSERT INTO simulation.recordings (series_id, number, format_version, saved, body)
                        SELECT {id}, number, 2, now(), '{walk.ToJson()}' FROM generate_series(2, 41) number;
                        INSERT INTO simulation.series (seed, state, queue_position, won, lost, failed, running_time,
                            latest_run_episodes, latest_run_time, created, actor_brain, actor_speed, vision_radius,
                            episodes, max_turns, map_block_share_percent, map_height, map_width,
                            map_enemy_count, map_enemy_distance, enemy_speed, enemy_vision_radius, enemy_brain, enemy_way, enemy_value)
                        SELECT 1, 3, 5, 0, 0, 0, '0', 0, '0', now(), 1, 3, 5, 1, 200, 20, 10, 10, 0, 5, 2, 5, 4, 1, 0
                        FROM generate_series(1, 40);
                        """);
                    await scenario.ExecuteAsync(
                        $"DELETE FROM simulation.recordings WHERE number > 1; DELETE FROM simulation.series WHERE id <> {id}");
                }
            },
            TestContext.CancellationToken);

        var totals = new HashSet<int>();
        try
        {
            for (var read = 0; read < 200 || totals.Count < 2; read++)
            {
                var series = await scenario.ReadAsync<PagedListDto<SeriesDto>>("/series?take=100");
                Assert.HasCount(series.Total, series.Items);
                var recordings = await scenario.ReadAsync<RecordingListDto>($"/series/{id}/recordings?take=100");
                Assert.HasCount(recordings.Total, recordings.Items);
                totals.UnionWith([series.Total, recordings.Total]);
                Assert.IsFalse(changes.IsFaulted, $"{changes.Exception}");
            }
        }
        finally
        {
            await done.CancelAsync();
            await changes;
        }

        Assert.AreSequenceEqual([1, 41], totals.Order());
    }

    private static async Task<(HttpStatusCode Status, string? Code, string? Text)> GetStateAsync(
        SeriesScenario scenario, long id, int step)
    {
        using var response = await scenario.Host.Client.GetAsync($"/api/series/{id}/recordings/1/state?step={step}");
        var answer = JsonElement.Parse(await response.Content.ReadAsStringAsync());
        return response.IsSuccessStatusCode
            ? (response.StatusCode, null, Describe(answer.Deserialize<MapDto>(JsonSerializerOptions.Web)!))
            : (response.StatusCode, answer.GetProperty("code").GetString(), null);
    }

    /// <summary>A completed series of one episode with this recording.</summary>
    private static async Task<long> InsertAsync(SeriesScenario scenario, Walk walk)
    {
        var id = await SavedRows.InsertSeriesAsync(
            scenario, [new ResultRow(false, walk.Turns, walk.Total, walk.Blocked, 5)], recordingMaximum: 100);
        await InsertRecordingAsync(scenario, id, walk);
        return id;
    }

    private static Task InsertRecordingAsync(SeriesScenario scenario, long id, Walk walk) => scenario.ExecuteAsync(
        $"""
        INSERT INTO simulation.recordings (series_id, number, format_version, saved, body)
        VALUES ({id}, 1, 2, now(), '{walk.ToJson()}')
        """);

    private static string Describe(MapDto map) => string.Join(
        ", ", map.Objects!.Select(item => $"{item!.Id} {item.Kind} {item.X} {item.Y}"));

    private static string DescribeStep(ViewedStepDto step) =>
        $"{step.Number} {step.Turn} {step.Actor} ({step.ActorPosition.X},{step.ActorPosition.Y}) {step.Action} {step.Result}:"
        + string.Concat(step.Changes.Select(change =>
            $" {change.Id} ({change.From.X},{change.From.Y})-({change.To.X},{change.To.Y})"));

    /// <summary>
    /// A random walk that the test makes itself, with every cell noted, so that nothing is calculated the way Host does it.
    /// It never enters the exit.
    /// </summary>
    private sealed class Walk
    {
        public const int Width = 9;
        public const int Height = 6;
        private const int Speed = 3;
        private const int Actor = 40;

        private static readonly (int Id, string Kind, int X, int Y)[] Things =
        [
            (3, "exit", 8, 5), (11, "block", 4, 2), (5, "block", 4, 3), (21, "block", 0, 1), (8, "block", 7, 0),
        ];

        private readonly List<(int X, int Y)> cells = [(1, 1)];
        private readonly List<string> actions = [];

        public Walk(int total)
        {
            var random = new Random(total);
            while (actions.Count < total)
            {
                var (action, x, y) = random.Next(9) switch
                {
                    0 => ("up", 0, 1),
                    1 => ("down", 0, -1),
                    2 => ("left", -1, 0),
                    3 => ("right", 1, 0),
                    4 => ("up-left", -1, 1),
                    5 => ("up-right", 1, 1),
                    6 => ("down-left", -1, -1),
                    7 => ("down-right", 1, -1),
                    _ => ("stay", 0, 0),
                };
                var from = cells[^1];
                var to = (X: from.X + x, Y: from.Y + y);
                var free = to is { X: >= 0 and < Width, Y: >= 0 and < Height }
                    && !Things.Any(thing => (thing.X, thing.Y) == to);
                actions.Add(action);
                cells.Add(free ? to : from);
            }
        }

        public int Total => actions.Count;

        public int Turns => GetTurn(Total);

        public int Blocked => Enumerable.Range(1, Total).Count(number => GetResult(number) == "blocked");

        /// <summary>As <see cref="RecordingViewingTests.Describe"/>: the actor is the first object.</summary>
        public string Describe(int step) => string.Join(
            ", ", GetObjects(step).Select(item => $"{item.Id} {item.Kind} {item.X} {item.Y}"));

        public string DescribeStep(int number)
        {
            var (from, to) = (cells[number - 1], cells[number]);
            return $"{number} {GetTurn(number)} {Actor} ({from.X},{from.Y}) {actions[number - 1]} {GetResult(number)}:"
                + (from == to ? "" : $" {Actor} ({from.X},{from.Y})-({to.X},{to.Y})");
        }

        /// <summary>The format of a saved recording, version 2.</summary>
        public string ToJson() => new JsonObject
        {
            ["initialState"] = new JsonObject
            {
                ["width"] = Width,
                ["height"] = Height,
                ["objects"] = new JsonArray(
                [
                    .. GetObjects(0).Select(item =>
                        new JsonObject { ["id"] = item.Id, ["kind"] = item.Kind, ["x"] = item.X, ["y"] = item.Y }),
                ]),
            },
            ["steps"] = new JsonArray(
            [
                .. Enumerable.Range(1, Total).Select(number => new JsonObject
                {
                    ["number"] = number,
                    ["turn"] = GetTurn(number),
                    ["actor"] = Actor,
                    ["action"] = actions[number - 1],
                    ["result"] = GetResult(number),
                    ["changes"] = GetResult(number) == "moved"
                        ? new JsonArray(new JsonObject { ["id"] = Actor, ["x"] = cells[number].X, ["y"] = cells[number].Y })
                        : [],
                }),
            ]),
        }.ToJsonString();

        private static int GetTurn(int number) => ((number - 1) / Speed) + 1;

        private string GetResult(int number) =>
            actions[number - 1] == "stay" ? "stayed" : cells[number - 1] == cells[number] ? "blocked" : "moved";

        private IEnumerable<(int Id, string Kind, int X, int Y)> GetObjects(int step) =>
            [(Actor, "actor", cells[step].X, cells[step].Y), .. Things];
    }

    /// <summary>Notes every read of a recording from the database and can hold one back after it.</summary>
    private sealed class RecordingReads
    {
        private readonly ConcurrentQueue<(long Series, int Episode)> all = [];
        private Hold? next;

        public IReadOnlyList<(long Series, int Episode)> All => [.. all];

        public Hold HoldNext()
        {
            var hold = new Hold();
            Volatile.Write(ref next, hold);
            return hold;
        }

        /// <summary>Puts this in front of the registered query.</summary>
        public void Register(IServiceCollection services)
        {
            var real = services.Last(service => service.ServiceType == typeof(IGetRecording)).ImplementationType!;
            services.AddSingleton<IGetRecording>(provider =>
                new Query(this, (IGetRecording)ActivatorUtilities.CreateInstance(provider, real)));
        }

        public sealed class Hold
        {
            private readonly TaskCompletionSource read = new(TaskCreationOptions.RunContinuationsAsynchronously);
            private readonly TaskCompletionSource release = new(TaskCreationOptions.RunContinuationsAsynchronously);

            public Task HasRead => read.Task;

            public void Release() => release.SetResult();

            public Task WaitAsync()
            {
                read.SetResult();
                return release.Task;
            }
        }

        private sealed class Query(RecordingReads reads, IGetRecording real) : IGetRecording
        {
            public async Task<Recording> ExecuteAsync(long seriesId, int episode, CancellationToken cancellationToken)
            {
                reads.all.Enqueue((seriesId, episode));
                var hold = Interlocked.Exchange(ref reads.next, null);
                var recording = await real.ExecuteAsync(seriesId, episode, cancellationToken);
                if (hold is not null)
                {
                    await hold.WaitAsync();
                }

                return recording;
            }
        }
    }
}
