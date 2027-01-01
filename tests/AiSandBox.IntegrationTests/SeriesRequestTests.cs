using System.Net;
using System.Net.Http.Json;
using System.Text;
using AiSandBox.Api.Dtos;
using Serilog.Events;

namespace AiSandBox.IntegrationTests;

/// <summary>What a request saves and returns, and what the log and the answers contain.</summary>
[TestClass]
[DoNotParallelize]
public sealed class SeriesRequestTests
{
    private const string EpisodeNumber = "EpisodeNumber";
    private const string SeriesId = "SeriesId";

    private static PostgresServer server = null!;

    public required TestContext TestContext { get; init; }

    [ClassInitialize]
    public static async Task GetServer(TestContext context) =>
        server = await PostgresServer.GetSharedAsync(context.CancellationToken);

    [TestMethod]
    public async Task EveryLimitIsAcceptedAndNothingOutsideIsSaved()
    {
        await using var scenario = await SeriesScenario.StartAsync(server, TestContext.CancellationToken);

        // The first one is held back, so the big ones only wait.
        await scenario.BringToAsync("Running");
        var defaults = new StartSeriesDto { Episodes = 1 };
        StartSeriesDto[] valid =
        [
            defaults,
            defaults with { Episodes = 1_000_000 },
            defaults with { Width = 2 }, defaults with { Width = 100 },
            defaults with { Height = 1 }, defaults with { Height = 100 },
            defaults with { BlockSharePercent = 0 }, defaults with { BlockSharePercent = 50 },
            defaults with { MaxTurns = 1 }, defaults with { MaxTurns = 10_000 },
            defaults with { ActorSpeed = 1 }, defaults with { ActorSpeed = 10 },
            defaults with { Threads = 1 }, defaults with { Threads = SeriesScenario.Processors },
            defaults with { Seed = long.MinValue }, defaults with { Seed = long.MaxValue },
            defaults with { Brain = "Random" },
        ];
        foreach (var dto in valid)
        {
            var started = await scenario.Host.StartSeriesAsync(dto, TestContext.CancellationToken);
            var saved = await scenario.GetAsync(started.Id);
            Assert.AreEqual(
                (dto.Episodes, dto.Width ?? 10, dto.Height ?? 10, (int?)(dto.BlockSharePercent ?? 20), dto.MaxTurns ?? 200),
                (saved.Episodes, saved.Width, saved.Height, saved.BlockSharePercent, saved.MaxTurns));
            Assert.AreEqual(
                (dto.ActorSpeed ?? 3, "Random", dto.Seed ?? started.Seed, dto.Threads, dto.Threads, "Queued"),
                (saved.ActorSpeed, saved.Brain, saved.Seed, saved.Threads, saved.RequestedThreads, saved.State));
        }

        var count = await CountSeriesAsync(scenario);
        StartSeriesDto[] invalid =
        [
            new(), defaults with { Episodes = 0 }, defaults with { Episodes = 1_000_001 }, defaults with { Width = 1 },
            defaults with { Height = 101 }, defaults with { BlockSharePercent = 51 }, defaults with { MaxTurns = 10_001 },
            defaults with { ActorSpeed = 11 }, defaults with { Threads = SeriesScenario.Processors + 1 },
            defaults with { Brain = "Clever" },
        ];
        foreach (var dto in invalid)
        {
            using var body = JsonContent.Create(dto);
            Assert.AreEqual(
                (HttpStatusCode.BadRequest, "ValidationFailed"),
                await scenario.SendForCodeAsync(HttpMethod.Post, "", body),
                dto.ToString());
        }

        Assert.AreEqual(count, await CountSeriesAsync(scenario));
    }

    /// <summary>
    /// Spec 0021, AC-28: raw requests to everything that starts or saves. The unit tests of Host have the fields of the answers;
    /// here nothing of it is in the database. The last ones are valid, null as an omitted field.
    /// </summary>
    [TestMethod]
    public async Task WrongEnemiesStartAndSaveNothing()
    {
        await using var scenario = await SeriesScenario.StartAsync(server, TestContext.CancellationToken);
        scenario.Brain.Know(1, 1);
        (string Path, string Start)[] endpoints =
        [
            ("live-runs", "\"seed\":1,"), ("series", "\"episodes\":1,\"seed\":1,"), ("presets", "\"name\":\"x\","), ("trainings", ""),
        ];
        const string count = """
            SELECT concat_ws(' ', (SELECT count(*) FROM simulation.series), (SELECT count(*) FROM simulation.presets),
                (SELECT count(*) FROM simulation.trainings))
            """;
        foreach (var (enemies, field) in new[]
        {
            ("""{"way":"Many","value":1}""", "way"), ("""{"way":"","value":1}""", "way"), ("""{"way":2,"value":1}""", "way"),
            ("""{"way":"PercentOfCells"}""", "value"), ("""{"way":"Per10x10ByArea","value":null}""", "value"),
            ("""{"way":"Per10x10BySide","value":1,"count":0}""", "count"), ("""{"way":"FixedNumber","count":1,"value":0}""", "value"),
            ("""{"way":"FixedNumber"}""", "count"), ("""{"count":1.5}""", "count"), ("""{"count":51}""", "count"),
            ("""{"way":"PercentOfCells","value":1.234}""", "value"), ("""{"way":"PercentOfCells","value":-0.01}""", "value"),
            ("""{"way":"PercentOfCells","value":50.01}""", "value"), ("""{"way":"PercentOfCells","value":"many"}""", "value"),
            ("""{"way":"Per10x10BySide","value":1e40}""", "value"),
        })
        {
            foreach (var (path, start) in endpoints)
            {
                var (status, body) = await PostAsync(path, $$"""{{{start}}"enemies":{{enemies}}}""");
                Assert.AreEqual(HttpStatusCode.BadRequest, status, $"{path} {enemies}: {body}");
                Assert.Contains($"\"enemies.{field}\"", body, $"{path} {enemies}");
            }
        }

        // With a ready map neither the way nor the value nor the number, also not 0.
        foreach (var enemies in new[] { """{"way":"FixedNumber"}""", """{"way":"PercentOfCells","value":0}""", """{"value":0}""", """{"count":0}""" })
        {
            var (status, body) = await PostAsync(
                "series", $$"""{"episodes":1,"startFrom":{"seriesId":1,"episode":1,"step":0},"enemies":{{enemies}}}""");
            Assert.AreEqual(HttpStatusCode.BadRequest, status, body);
            Assert.Contains("\"enemies.", body);
        }

        Assert.AreSequenceEqual(["0 1 0"], await scenario.QueryAsync(count));
        using (var current = await scenario.Host.Client.GetAsync("/api/live-runs/current", TestContext.CancellationToken))
        {
            Assert.AreEqual(HttpStatusCode.NoContent, current.StatusCode);
        }

        // As a program of before sends it, and the largest value on 50x50.
        foreach (var (enemies, expected) in new[]
        {
            ("""{"count":2}""", ("FixedNumber", null, 2)),
            ("""{"way":null,"count":2,"value":null}""", ("FixedNumber", (decimal?)null, 2)),
            ("""{"way":"PercentOfCells","value":2.01,"count":null}""", ("PercentOfCells", 2.01m, 50)),
        })
        {
            var (status, body) = await PostAsync(
                "series", $$"""{"episodes":1,"seed":1,"width":50,"height":50,"maxTurns":2,"enemies":{{enemies}}}""");
            Assert.AreEqual(HttpStatusCode.Created, status, body);
            var saved = (await scenario.GetAsync(System.Text.Json.JsonElement.Parse(body).GetProperty("id").GetInt64())).Enemies;
            Assert.AreEqual(expected, (saved.Way, saved.Value, saved.Count!.Value));
        }

        async Task<(HttpStatusCode, string)> PostAsync(string path, string json)
        {
            using var content = new StringContent(json, Encoding.UTF8, "application/json");
            using var response = await scenario.Host.Client.PostAsync($"/api/{path}", content, TestContext.CancellationToken);
            return (response.StatusCode, await response.Content.ReadAsStringAsync(TestContext.CancellationToken));
        }
    }

    [TestMethod]
    public async Task ListHasTheNewestFirstInPages()
    {
        await using var scenario = await SeriesScenario.StartAsync(server, TestContext.CancellationToken);
        scenario.Brain.Holds = _ => true;
        var ids = new List<long>
        {
            (await scenario.StartSeriesAsync(1, long.MinValue)).Id,
            (await scenario.StartSeriesAsync(1, long.MaxValue)).Id,
        };
        while (ids.Count < 25)
        {
            ids.Add((await scenario.StartSeriesAsync(1)).Id);
        }

        ids.Reverse();
        Assert.AreSequenceEqual(Enumerable.Range(1, 25).Select(id => (long)id).Reverse(), ids);
        await AssertPageAsync("", ids.Take(20));
        await AssertPageAsync("?skip=20", ids.Skip(20));
        await AssertPageAsync("?take=100", ids);
        await AssertPageAsync("?take=1", ids.Take(1));
        await AssertPageAsync("?skip=3&take=2", ids.Skip(3).Take(2));
        await AssertPageAsync("?skip=25", []);
        foreach (var query in new[] { "?skip=-1", "?take=0", "?take=101", "?take=x", "/abc", "/9223372036854775808" })
        {
            Assert.AreEqual(
                (HttpStatusCode.BadRequest, "ValidationFailed"),
                await scenario.SendForCodeAsync(HttpMethod.Get, query),
                query);
        }

        // As text: a number of JSON has no fixed size.
        var text = await scenario.Host.Client.GetStringAsync("/api/series?take=100", TestContext.CancellationToken);
        Assert.Contains("\"seed\":-9223372036854775808", text);
        Assert.Contains("\"seed\":9223372036854775807", text);
        Assert.AreEqual(long.MinValue, (await scenario.GetAsync(1)).Seed);
        Assert.AreEqual(long.MaxValue, (await scenario.GetAsync(2)).Seed);

        async Task AssertPageAsync(string query, IEnumerable<long> expected)
        {
            var page = await scenario.Host.Client.GetFromJsonAsync<PagedListDto<SeriesDto>>(
                $"/api/series{query}", TestContext.CancellationToken);
            Assert.AreSequenceEqual(expected, page!.Items.Select(series => series.Id), query);
            Assert.AreEqual(ids.Count, page.Total, query);
        }
    }

    /// <summary>
    /// A series in every state without a key, with one of a live run, and with keys that only look like one. The interrupted
    /// ones hold the queue, so Host changes nothing.
    /// </summary>
    [TestMethod]
    public async Task FiltersOfTheListHaveTheirItemsAndTotalOnEveryPage()
    {
        await using var scenario = await SeriesScenario.StartAsync(server, TestContext.CancellationToken);
        string[] states = ["Interrupted", "Queued", "Completed", "Running", "Stopped", "Failed"];
        int[] numbers = [4, 1, 5, 2, 3, 6];
        Func<int, string?>[] keys =
        [
            _ => null, _ => $"live:{Guid.NewGuid()}", number => $"live-{number}", number => $"LIVE:{number}",
            number => $"{number}live:", number => $"live{number}",
        ];
        var saved = new List<(long Id, string State, bool IsLiveRun)>();
        for (var number = 0; number < states.Length * keys.Length; number++)
        {
            var (state, key) = (number % states.Length, number / states.Length);
            var id = await SavedRows.InsertSeriesAsync(scenario, [], state: numbers[state], left: 1);
            if (keys[key](number) is { } text)
            {
                await scenario.ExecuteAsync($"UPDATE simulation.series SET request_key = '{text}' WHERE id = {id}");
            }

            saved.Insert(0, (id, states[state], key == 1));
        }

        string[] unfinished = ["Running", "Queued", "Interrupted"];
        await AssertListAsync("", _ => true, 36);
        await AssertListAsync("origin=LiveRun", series => series.IsLiveRun, 6);
        await AssertListAsync("origin=Series", series => !series.IsLiveRun, 30);
        await AssertListAsync("unfinished=true", series => unfinished.Contains(series.State), 18);
        await AssertListAsync("unfinished=false", _ => true, 36);
        await AssertListAsync(
            "origin=LiveRun&unfinished=true", series => series.IsLiveRun && unfinished.Contains(series.State), 3);
        await AssertListAsync(
            "origin=Series&unfinished=true", series => !series.IsLiveRun && unfinished.Contains(series.State), 15);

        foreach (var query in new[] { "?origin=Other", "?origin=live:", "?unfinished=maybe", "?origin=LiveRun&take=101" })
        {
            Assert.AreEqual(
                (HttpStatusCode.BadRequest, "ValidationFailed"),
                await scenario.SendForCodeAsync(HttpMethod.Get, query),
                query);
        }

        async Task AssertListAsync(
            string filter, Func<(long Id, string State, bool IsLiveRun), bool> matches, int total)
        {
            var expected = saved.Where(matches).Select(series => (series.Id, series.State)).ToArray();
            Assert.HasCount(total, expected);
            foreach (var (skip, take) in new[] { (0, 1), (0, 100), (0, 4), (4, 4), (total - 1, 20), (total, 20) })
            {
                var query = $"/series?skip={skip}&take={take}&{filter}";
                var page = await scenario.ReadAsync<PagedListDto<SeriesDto>>(query);
                Assert.AreSequenceEqual(
                    expected.Skip(skip).Take(take), page.Items.Select(series => (series.Id, series.State)), query);
                Assert.AreEqual(total, page.Total, query);
            }

            var first = await scenario.ReadAsync<PagedListDto<SeriesDto>>($"/series?{filter}");
            Assert.AreSequenceEqual(expected.Take(20), first.Items.Select(series => (series.Id, series.State)), filter);
        }
    }

    [TestMethod]
    public async Task UnreadableResumeChangesNothing()
    {
        await using var scenario = await SeriesScenario.StartAsync(server, TestContext.CancellationToken);
        var series = await scenario.BringToAsync("Stopped");
        var before = await scenario.GetSnapshotAsync(series.Id);

        foreach (var text in new[] { "nonsense", """{"threads":"many"}""", """{"threads":9}""", """{"threads":0}""" })
        {
            using var body = new StringContent(text, Encoding.UTF8, "application/json");
            Assert.AreEqual(
                (HttpStatusCode.BadRequest, "ValidationFailed"),
                await scenario.SendForCodeAsync(HttpMethod.Post, $"/{series.Id}/resume", body),
                text);
        }

        Assert.AreSequenceEqual(before, await scenario.GetSnapshotAsync(series.Id));
    }

    [TestMethod]
    public async Task TextOfAnExceptionIsOnlyInTheLog()
    {
        await using var scenario = await SeriesScenario.StartAsync(server, TestContext.CancellationToken);

        var series = await scenario.BringToAsync("Failed");

        var progress = await scenario.GetAsync(series.Id);
        Assert.AreEqual(
            ("FailedEpisodesLimitReached", "Unexpected", 10, SeriesScenario.SavedResults),
            (progress.FailureReason, progress.LastErrorCode, progress.Failed, progress.Won + progress.Lost));
        var answers = await scenario.Host.Client.GetStringAsync("/api/series", TestContext.CancellationToken)
            + await scenario.Host.Client.GetStringAsync($"/api/series/{series.Id}", TestContext.CancellationToken);
        Assert.DoesNotContain(SeriesScenario.FailureText, answers);
        var rows = await scenario.QueryAsync(
            "SELECT s::text FROM simulation.series s UNION ALL SELECT r::text FROM simulation.episode_results r");
        Assert.HasCount(1 + SeriesScenario.SavedResults, rows);
        Assert.IsFalse(rows.Any(row => row.Contains(SeriesScenario.FailureText, StringComparison.Ordinal)));
        Assert.AreEqual(10, scenario.Events.Count(entry => entry.Exception?.Message == SeriesScenario.FailureText));
    }

    [TestMethod]
    public async Task LinesOfAnEpisodeHaveItsIdsAndOtherLinesDoNot()
    {
        await using var scenario = await SeriesScenario.StartAsync(
            server,
            TestContext.CancellationToken,
            new Dictionary<string, string?> { ["Serilog:MinimumLevel:Override:AiSandBox"] = "Debug" });
        scenario.Brain.Holds = _ => true;
        const long seed = 500;
        var series = await scenario.StartSeriesAsync(6, seed, threads: 2);
        await SeriesHost.WaitUntilAsync(
            () => Task.FromResult((scenario.Brain.Started.Count == 2, "Two episodes are held back.")),
            TestContext.CancellationToken);

        // Requests while both episodes run.
        await scenario.GetAsync(series.Id);
        var next = await scenario.StartSeriesAsync(3);
        scenario.Brain.Release();
        await scenario.WaitForStateAsync(next.Id, "Completed");

        var events = scenario.Events;
        var inside = events.Where(entry => entry.Properties.ContainsKey(EpisodeNumber)).ToArray();
        var engine = events.Where(entry => IsFrom(entry, "AiSandBox.Simulation.Application.EpisodeRunner")).ToArray();
        var brain = events.Where(entry => IsFrom(entry, "AiSandBox.Decision")).ToArray();
        Assert.HasCount(6 + 3, brain);
        Assert.HasCount(engine.Length + brain.Length, inside);

        // Lines with the seed of their episode prove that the ids are those of the same episode.
        foreach (var entry in engine.Concat(brain).Where(entry => entry.Properties.ContainsKey("Seed")))
        {
            var id = (long)GetValue(entry, SeriesId);
            var key = new EpisodeKey(id == series.Id ? series.Seed : next.Seed, (int)GetValue(entry, EpisodeNumber));
            Assert.AreEqual(key.Seed, GetValue(entry, "Seed"));
        }

        // The other lines are the steps: each episode has as many as its result says.
        var steps = engine
            .Where(entry => entry.MessageTemplate.Text.StartsWith("Step ", StringComparison.Ordinal))
            .GroupBy(entry => (Id: (long)GetValue(entry, SeriesId), Number: (int)GetValue(entry, EpisodeNumber)))
            .OrderBy(group => group.Key)
            .Select(group => $"{group.Key.Id} {group.Key.Number} {group.Count()}");
        Assert.AreSequenceEqual(
            await scenario.QueryAsync(
                "SELECT concat_ws(' ', series_id, number, steps) FROM simulation.episode_results ORDER BY series_id, number"),
            steps);

        var requests = events.Where(entry => IsFrom(entry, "Serilog.AspNetCore.RequestLoggingMiddleware")).ToArray();
        Assert.IsGreaterThanOrEqualTo(4, requests.Length);
        Assert.IsFalse(requests.Any(
            entry => entry.Properties.ContainsKey(EpisodeNumber) || entry.Properties.ContainsKey(SeriesId)));
    }

    private static bool IsFrom(LogEvent entry, string category) =>
        entry.Properties.TryGetValue("SourceContext", out var source)
        && ((string)((ScalarValue)source).Value!).StartsWith(category, StringComparison.Ordinal);

    private static object GetValue(LogEvent entry, string property) => ((ScalarValue)entry.Properties[property]).Value!;

    private static async Task<string> CountSeriesAsync(SeriesScenario scenario) =>
        (await scenario.QueryAsync("SELECT count(*)::text FROM simulation.series")).Single();
}
