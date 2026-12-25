using System.Net;
using System.Text.Json;
using AiSandBox.Api.Dtos;

namespace AiSandBox.IntegrationTests;

/// <summary>A start that is sent again with the same key, in the real database.</summary>
[TestClass]
[DoNotParallelize]
public sealed class SeriesRequestKeyTests
{
    private const string Insert = "INSERT INTO simulation.series";

    private static readonly StartSeriesDto RandomSeed = new() { Episodes = 1 };

    private static PostgresServer server = null!;

    public required TestContext TestContext { get; init; }

    [ClassInitialize]
    public static async Task StartServer(TestContext context) =>
        server = await PostgresServer.StartAsync(context.CancellationToken);

    [ClassCleanup]
    public static async Task RemoveServer()
    {
        if (server is not null)
        {
            await server.DisposeAsync();
        }
    }

    [TestMethod]
    public async Task SameKeyGivesTheSameSeriesAndSeed()
    {
        await using var scenario = await SeriesScenario.StartAsync(server, TestContext.CancellationToken);
        await scenario.BringToAsync("Running");
        var longest = new string('k', 100);

        var first = await StartAsync(scenario, longest);
        var second = await StartAsync(scenario, longest);
        var other = await StartAsync(scenario, longest[1..]);

        Assert.AreEqual(HttpStatusCode.Created, first.Status);
        Assert.AreEqual((HttpStatusCode.OK, first.Series), second);
        Assert.AreEqual(HttpStatusCode.Created, other.Status);
        Assert.AreNotEqual(first.Series.Id, other.Series.Id);

        // The key is known after a restart of Host and as long as the series exists.
        scenario.Brain.Release(_ => true);
        await scenario.RestartAsync();
        Assert.AreEqual((HttpStatusCode.OK, first.Series), await StartAsync(scenario, longest));
        Assert.AreEqual("3", await CountAsync(scenario));
        foreach (var key in new[] { longest + "k", "a:b" })
        {
            var (status, _, code) = await scenario.PostAsync("/series", RandomSeed, key);
            Assert.AreEqual((HttpStatusCode.BadRequest, "ValidationFailed"), (status, code), $"Key '{key}'");
        }

        Assert.AreEqual("3", await CountAsync(scenario));
        Assert.AreEqual(HttpStatusCode.NoContent, await scenario.SendAsync(HttpMethod.Delete, $"/{first.Series.Id}"));
        var again = await StartAsync(scenario, longest);
        Assert.AreEqual(HttpStatusCode.Created, again.Status);
        Assert.AreNotEqual(first.Series.Id, again.Series.Id);
    }

    [TestMethod]
    public async Task SameKeyAtTheSameTimeCreatesOneSeries()
    {
        await using var scenario = await SeriesScenario.StartAsync(server, TestContext.CancellationToken);
        await scenario.BringToAsync("Running");
        for (var round = 1; round <= 10; round++)
        {
            var answers = await Task.WhenAll(
                Enumerable.Range(0, 6).Select(_ => StartAsync(scenario, $"round-{round}")));

            Assert.HasCount(1, answers.Select(answer => answer.Series).Distinct());
            Assert.HasCount(1, answers.Where(answer => answer.Status == HttpStatusCode.Created));
            Assert.HasCount(5, answers.Where(answer => answer.Status == HttpStatusCode.OK));
            Assert.AreEqual($"{round + 1}", await CountAsync(scenario));
        }
    }

    /// <summary>
    /// Another connection has saved the key, but its commit comes after Host has looked for it. The transaction of the test
    /// stands for the save of an earlier start that Host has given up.
    /// </summary>
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task CommitThatComesLateIsFoundAndIsNoLossOfTheDatabase(bool committed)
    {
        const string key = "late-commit";
        await using var scenario = await SeriesScenario.StartAsync(server, TestContext.CancellationToken);
        var running = await scenario.BringToAsync("Running");
        await using var earlier = await TestTransaction.BeginAsync(
            scenario.Database,
            $"""
            {Insert} (id, seed, state, queue_position, won, lost, failed, running_time, latest_run_episodes, latest_run_time,
                created, actor_brain, actor_speed, vision_radius, episodes, max_turns, map_block_share_percent, map_height,
                map_width, map_enemy_count, map_enemy_distance, enemy_speed, enemy_vision_radius, enemy_brain, request_key)
            VALUES (500, -42, 3, 50, 0, 0, 0, '0', 0, '0', now(), 1, 3, 5, 1, 200, 20, 10, 10, 0, 5, 2, 5, 4, '{key}')
            """,
            TestContext.CancellationToken);

        var start = StartAsync(scenario, key);
        await scenario.WaitForBlockedAsync(Insert);
        Assert.IsFalse(start.IsCompleted);
        await (committed
            ? earlier.CommitAsync(TestContext.CancellationToken)
            : earlier.RollbackAsync(TestContext.CancellationToken));
        var (status, series) = await start;

        Assert.AreEqual(committed ? HttpStatusCode.OK : HttpStatusCode.Created, status);
        Assert.AreEqual(committed, series == new SeriesStartedDto(500, -42), series.ToString());
        Assert.AreEqual((HttpStatusCode.OK, series), await StartAsync(scenario, key));
        Assert.AreEqual("2", await CountAsync(scenario));

        // A loss would interrupt the running series.
        Assert.AreEqual("Running", (await scenario.GetAsync(running.Id)).State);
        Assert.DoesNotContain(
            entry => entry.MessageTemplate.Text.StartsWith("The database is", StringComparison.Ordinal), scenario.Events);
        scenario.Brain.Release();
        await scenario.WaitForStateAsync(running.Id, "Completed");
    }

    /// <summary>The start is saved or not, the client does not know. It sends the same again.</summary>
    [TestMethod]
    public async Task StartThatTheClientHasGivenUpCanBeSentAgain()
    {
        await using var scenario = await SeriesScenario.StartAsync(server, TestContext.CancellationToken);
        await scenario.BringToAsync("Running");
        for (var round = 1; round <= 5; round++)
        {
            var key = $"given-up-{round}";

            // Reads go on, inserts wait.
            await using var blocker = await TestTransaction.BeginAsync(
                scenario.Database, "LOCK TABLE simulation.series IN SHARE MODE", TestContext.CancellationToken);
            using var giveUp = new CancellationTokenSource();
            var lost = scenario.PostAsync("/series", RandomSeed, key, giveUp.Token);
            await scenario.WaitForBlockedAsync(Insert);
            await giveUp.CancelAsync();

            // Host has begun with the save and brings it to its end, although nobody waits any more.
            var repeated = StartAsync(scenario, key);
            await blocker.RollbackAsync(TestContext.CancellationToken);
            var (_, series) = await repeated;
            await Assert.ThrowsAsync<OperationCanceledException>(() => lost);

            Assert.AreSequenceEqual(
                [$"{series.Id} {series.Seed}"],
                await scenario.QueryAsync($"SELECT concat_ws(' ', id, seed) FROM simulation.series WHERE request_key = '{key}'"));
            Assert.AreEqual((HttpStatusCode.OK, series), await StartAsync(scenario, key));
        }

        Assert.DoesNotContain(
            entry => entry.MessageTemplate.Text.StartsWith("The database is", StringComparison.Ordinal), scenario.Events);
    }

    /// <summary>The seed is not in the request, so an equal one can only come from the saved series.</summary>
    private static async Task<(HttpStatusCode Status, SeriesStartedDto Series)> StartAsync(SeriesScenario scenario, string key)
    {
        var (status, text, code) = await scenario.PostAsync("/series", RandomSeed, key);
        Assert.IsNull(code, text);
        return (status, JsonSerializer.Deserialize<SeriesStartedDto>(text, JsonSerializerOptions.Web)!);
    }

    private static async Task<string> CountAsync(SeriesScenario scenario) =>
        (await scenario.QueryAsync("SELECT count(*)::text FROM simulation.series")).Single();
}
