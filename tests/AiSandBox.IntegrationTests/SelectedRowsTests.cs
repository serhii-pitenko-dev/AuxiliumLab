using System.Net;
using AiSandBox.Api.Dtos;
using AiSandBox.Tests.Shared;

namespace AiSandBox.IntegrationTests;

/// <summary>Spec 0021, AC-1, AC-5 and AC-7: the ids of "Select all" and the deletion of several rows, in the real database.</summary>
[TestClass]
[DoNotParallelize]
public sealed class SelectedRowsTests
{
    /// <summary>More than the largest page of a list.</summary>
    private const int Rows = 150;

    private const int Changes = 120;

    private static readonly byte[] Model = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", "model-v2-r3.onnx"));

    private static PostgresServer server = null!;

    public required TestContext TestContext { get; init; }

    [ClassInitialize]
    public static async Task GetServer(TestContext context) =>
        server = await PostgresServer.GetSharedAsync(context.CancellationToken);

    /// <summary>
    /// Every change is one transaction that adds a row, finishes one and deletes one. So at every moment the ids of a list are the
    /// numbers from its lowest to its highest one, always equally many; ids of two moments would have a gap or another number.
    /// </summary>
    [TestMethod]
    [DataRow("/series/ids", 2 * Rows)]
    [DataRow("/series/ids?origin=Series", 2 * Rows)]
    [DataRow("/series/ids?unfinished=true", Rows)]
    [DataRow("/statistics/series/ids", Rows)]
    [DataRow("/trainings/ids", 2 * Rows)]
    [DataRow("/series/1/recordings/ids", Rows)]
    public async Task IdsAreThoseOfOneMoment(string path, int count)
    {
        await using var scenario = await SeriesScenario.StartAsync(server, TestContext.CancellationToken);
        await scenario.ExecuteAsync(path switch
        {
            "/trainings/ids" => $"{AddTrainings(2 * Rows)}; UPDATE simulation.trainings SET state = 3 WHERE id <= {Rows}",
            "/series/1/recordings/ids" => $"{AddSeries(1, 5)}; {AddResultsAndRecordings}",
            _ => $"{AddSeries(2 * Rows, 4)}; UPDATE simulation.series SET state = 5 WHERE id <= {Rows}",
        });
        var writing = Task.Run(async () =>
        {
            for (var change = 1; change <= Changes; change++)
            {
                await scenario.ExecuteAsync(path switch
                {
                    "/trainings/ids" =>
                        $"BEGIN; {AddTrainings(1)}; UPDATE simulation.trainings SET state = 3 WHERE id = {Rows + change}; "
                        + $"DELETE FROM simulation.trainings WHERE id = {change}; COMMIT",
                    "/series/1/recordings/ids" =>
                        $"BEGIN; {AddRecordings(Rows + change, Rows + change)}; "
                        + $"DELETE FROM simulation.recordings WHERE number = {change}; COMMIT",
                    _ => $"BEGIN; {AddSeries(1, 4)}; UPDATE simulation.series SET state = 5 WHERE id = {Rows + change}; "
                        + $"DELETE FROM simulation.series WHERE id = {change}; COMMIT",
                });
            }
        });

        var moments = new HashSet<long>();
        do
        {
            var rows = await scenario.ReadAsync<ListedRowDto[]>(path);
            var lowest = rows.Min(row => row.Id);
            var expected = Enumerable.Range(0, count).Select(index => lowest + index);
            Assert.AreSequenceEqual(path.Contains("recordings") ? expected : expected.Reverse(), rows.Select(row => row.Id));
            moments.Add(lowest);
            if (path.Contains("unfinished"))
            {
                Assert.IsTrue(rows.All(row => row.State == "Interrupted"));
            }
        }
        while (!writing.IsCompleted);

        await writing;
        Assert.IsGreaterThan(5, moments.Count);
    }

    /// <summary>AC-5: the newer one still waits and plays against the model of the older one. Newest first, as the list sends it.</summary>
    [TestMethod]
    public async Task TrainingAndTheQueuedOneAgainstItsModelAreBothDeleted()
    {
        await using var trainer = await ScriptedTrainer.StartAsync(call => call.PlayAsync(Model, (_, game) => 1 + game));
        await using var scenario = await SeriesScenario.StartAsync(
            server, TestContext.CancellationToken, new() { ["Trainer:Address"] = trainer.Address });
        scenario.Brain.Know(1 ^ 0x547261696E696E67, 1000);
        var older = await StartAsync(new StartTrainingDto
        {
            Learns = "Enemies", Seed = 1, Enemies = new EnemySettingsDto { Count = 1, VisionRadius = 3 }, Stages = [Stage],
        });
        await SeriesHost.WaitUntilAsync(
            async () => ((await scenario.ReadAsync<TrainingDto>($"/trainings/{older}")).State == "Completed", "It has not completed."),
            TestContext.CancellationToken);
        var running = await scenario.BringToAsync("Running");
        var newer = await StartAsync(new StartTrainingDto
        {
            Learns = "Hero", Seed = 1, Enemies = new EnemySettingsDto { Count = 1, Brain = "TrainedModel", ModelId = older }, Stages = [Stage],
        });
        var listed = await scenario.ReadAsync<ListedRowDto[]>("/trainings/ids");
        Assert.AreSequenceEqual([(newer, "Queued"), (older, "Completed")], listed.Select(row => (row.Id, row.State)));

        foreach (var row in listed)
        {
            using var response = await scenario.Host.Client.DeleteAsync($"/api/trainings/{row.Id}", TestContext.CancellationToken);
            Assert.AreEqual(HttpStatusCode.NoContent, response.StatusCode);
        }

        Assert.IsEmpty(await scenario.ReadAsync<ListedRowDto[]>("/trainings/ids"));
        Assert.AreSequenceEqual(
            ["0 0 0"],
            await scenario.QueryAsync(
                """
                SELECT concat_ws(' ', (SELECT count(*) FROM simulation.trainings), (SELECT count(*) FROM simulation.training_stages),
                    (SELECT count(*) FROM simulation.trained_models))
                """));
        scenario.Brain.Release();
        await scenario.WaitForStateAsync(running.Id, "Completed");

        async Task<long> StartAsync(StartTrainingDto training)
        {
            var (status, text, _) = await scenario.PostAsync("/trainings", training);
            Assert.AreEqual(HttpStatusCode.Created, status, text);
            return System.Text.Json.JsonElement.Parse(text).GetProperty("id").GetInt64();
        }
    }

    [TestMethod]
    public async Task RunningQueuedAndCompletedSeriesAreDeletedAndTheQueueGoesOn()
    {
        await using var scenario = await SeriesScenario.StartAsync(server, TestContext.CancellationToken);
        var recording = new RecordingSettingsDto { Maximum = 2 };
        var completed = await scenario.RunSeriesAsync(new StartSeriesDto { Episodes = 3, Seed = 1, Recording = recording });
        scenario.Brain.Holds = key => key.SeriesSeed == 2 && key.Number > 2;
        var running = await scenario.StartSeriesAsync(new StartSeriesDto { Episodes = 9, Seed = 2, Threads = 1, Recording = recording });
        await scenario.Host.WaitForSeriesAsync(running.Id, series => series.Done == 2, TestContext.CancellationToken);
        var queued = await scenario.StartSeriesAsync(new StartSeriesDto { Episodes = 3, Seed = 3, Recording = recording });
        var next = await scenario.StartSeriesAsync(new StartSeriesDto { Episodes = 3, Seed = 4, Recording = recording });
        Assert.AreSequenceEqual(["5 4"], await CountAsync());
        var ids = (await scenario.ReadAsync<ListedRowDto[]>("/series/ids")).Select(row => row.Id).ToArray();
        Assert.AreSequenceEqual([next.Id, queued.Id, running.Id, completed.Id], ids);

        foreach (var id in ids.Skip(1))
        {
            Assert.AreEqual(HttpStatusCode.NoContent, await scenario.SendAsync(HttpMethod.Delete, $"/{id}"));
        }

        var last = await scenario.WaitForStateAsync(next.Id, "Completed");
        Assert.AreEqual((3, 2), (last.Done, last.Recordings));
        Assert.AreEqual(next.Id, (await scenario.ReadAsync<ListedRowDto[]>("/series/ids")).Single().Id);
        Assert.AreEqual(next.Id, (await scenario.ReadAsync<ListedRowDto[]>("/statistics/series/ids")).Single().Id);
        Assert.AreSequenceEqual(["3 2"], await CountAsync());
        Assert.DoesNotContain(key => key.SeriesSeed == 3, scenario.Brain.Started);

        Task<string[]> CountAsync() => scenario.QueryAsync(
            "SELECT concat_ws(' ', (SELECT count(*) FROM simulation.episode_results), (SELECT count(*) FROM simulation.recordings))");
    }

    private static StartTrainingStageDto Stage => new() { Width = 10, Height = 10, Episodes = 100, MaxTurns = 2 };

    private static string AddResultsAndRecordings =>
        $"""
        INSERT INTO simulation.episode_results (series_id, number, outcome, turns, steps, all_steps, blocked_steps)
        SELECT 1, number, 2, 1, 1, 1, 0 FROM generate_series(1, {Rows + Changes}) number;
        {AddRecordings(1, Rows)}
        """;

    private static string AddRecordings(int from, int to) =>
        "INSERT INTO simulation.recordings (series_id, number, format_version, saved, body) "
        + $"SELECT 1, number, 1, now(), jsonb_build_object() FROM generate_series({from}, {to}) number";

    /// <param name="state">4 is Interrupted: Host changes nothing in these and starts nothing behind them.</param>
    private static string AddSeries(int count, int state) =>
        $"""
        INSERT INTO simulation.series (seed, used_threads, state, queue_position, won, lost, failed, running_time,
            latest_run_episodes, latest_run_time, created, first_started, actor_brain, actor_speed, vision_radius, episodes,
            max_turns, map_block_share_percent, map_height, map_width, map_enemy_count, map_enemy_distance, enemy_speed,
            enemy_vision_radius, enemy_brain, enemy_way, enemy_value)
        SELECT 1, 1, {state}, (SELECT coalesce(max(queue_position), 0) FROM simulation.series) + number, 0, 0, 0, '0', 0, '0', now(), now(),
            1, 3, 5, 9, 200, 20, 10, 10, 0, 5, 2, 5, 4, 1, 0
        FROM generate_series(1, {count}) number
        """;

    /// <summary>Failed ones, so Host does nothing with them.</summary>
    private static string AddTrainings(int count) =>
        $"""
        INSERT INTO simulation.trainings (revision, name, normalized_name, seed, state, queue_position, created, ended,
            threshold_not_reached, actor_speed, block_share_percent, exit_reward, penalty, threshold_percent, vision_radius, learns,
            enemy_way, enemy_value, enemy_count, enemy_distance, enemy_speed, enemy_vision_radius, hero_learnings)
        SELECT 1, id, id, 1, 4, 1, now(), now(), false, 3, 20, 1, -1, 55, 3, 1, 1, 0, 0, 5, 2, 5, 0
        FROM (SELECT gen_random_uuid()::text AS id FROM generate_series(1, {count})) name
        """;
}
