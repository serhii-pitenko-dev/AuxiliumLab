using System.Net;
using System.Text.Json;
using AiSandBox.Api.Dtos;

namespace AiSandBox.IntegrationTests;

/// <summary>
/// The presets in the real database, above all their limits for two transactions at the same time: both requests wait for a
/// lock of the test and go on at the same moment.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class PresetStorageTests
{
    private const int Rounds = 5;
    private const string HostLock = "LOCK TABLE simulation.presets";
    private const string AnyLock = "LOCK TABLE simulation.presets IN SHARE ROW EXCLUSIVE MODE";

    private static readonly EnemiesDto NoEnemies =
        new() { Way = "FixedNumber", Value = null, Count = 0, Distance = 5, Speed = 2, VisionRadius = 5, Brain = "Chaser" };

    /// <summary>The defaults of the settings, written a second time on purpose.</summary>
    private static readonly PresetDto Default = new()
    {
        Id = 1,
        Name = "Default",
        Width = 10,
        Height = 10,
        BlockSharePercent = 20,
        MaxTurns = 200,
        ActorSpeed = 3,
        VisionRadius = 5,
        Brain = "Random",
        ModelId = null,
        ModelName = null,
        Enemies = NoEnemies,
    };

    private static PostgresServer server = null!;

    public required TestContext TestContext { get; init; }

    [ClassInitialize]
    public static async Task GetServer(TestContext context) =>
        server = await PostgresServer.GetSharedAsync(context.CancellationToken);

    [TestMethod]
    public async Task PresetsAreSavedListedByNameAndDeleted()
    {
        await using var scenario = await SeriesScenario.StartAsync(server, TestContext.CancellationToken);
        Assert.AreSequenceEqual([Default], await ListAsync(scenario));
        var wanted = new SavePresetDto
        {
            Name = "zebra",
            Width = 100,
            Height = 1,
            BlockSharePercent = 50,
            MaxTurns = 10_000,
            ActorSpeed = 10,
            VisionRadius = 100,
            Brain = "random",
        };

        var zebra = await SaveAsync(scenario, wanted);
        var apple = await SaveAsync(scenario, new SavePresetDto { Name = "apple" });
        var longest = await SaveAsync(scenario, new SavePresetDto { Name = new string('m', 50) });

        Assert.AreEqual(
            new PresetDto
            {
                Id = zebra.Id,
                Name = "zebra",
                Width = 100,
                Height = 1,
                BlockSharePercent = 50,
                MaxTurns = 10_000,
                ActorSpeed = 10,
                VisionRadius = 100,
                Brain = "Random",
                ModelId = null,
                ModelName = null,
                Enemies = NoEnemies,
            },
            zebra);
        Assert.AreEqual(Default with { Id = apple.Id, Name = "apple" }, apple);
        Assert.AreSequenceEqual([apple, Default, longest, zebra], await ListAsync(scenario));

        // Refused, and nothing changes.
        foreach (var (preset, status, code) in new[]
        {
            (wanted with { Name = "ZEBRA" }, HttpStatusCode.Conflict, "PresetNameTaken"),
            (wanted with { Name = "dEFAULT" }, HttpStatusCode.Conflict, "PresetNameTaken"),
            (wanted with { Name = "" }, HttpStatusCode.BadRequest, "ValidationFailed"),
            (wanted with { Name = null }, HttpStatusCode.BadRequest, "ValidationFailed"),
            (wanted with { Name = " x" }, HttpStatusCode.BadRequest, "ValidationFailed"),
            (wanted with { Name = new string('x', 51) }, HttpStatusCode.BadRequest, "ValidationFailed"),
            (wanted with { Name = "x", Width = 1 }, HttpStatusCode.BadRequest, "ValidationFailed"),
            (wanted with { Name = "x", MaxTurns = 10_001 }, HttpStatusCode.BadRequest, "ValidationFailed"),
            (wanted with { Name = "x", Brain = "Clever" }, HttpStatusCode.BadRequest, "ValidationFailed"),
        })
        {
            var answer = await scenario.PostAsync("/presets", preset);
            Assert.AreEqual((status, code), (answer.Status, answer.Code), preset.ToString());
        }

        Assert.AreEqual((HttpStatusCode.NotFound, "PresetNotFound"), await DeleteAsync(scenario, 99));
        await scenario.RestartAsync();
        Assert.AreSequenceEqual([apple, Default, longest, zebra], await ListAsync(scenario));

        foreach (var preset in new[] { Default, zebra, longest })
        {
            Assert.AreEqual((HttpStatusCode.NoContent, null), await DeleteAsync(scenario, preset.Id));
        }

        Assert.AreEqual((HttpStatusCode.Conflict, "LastPreset"), await DeleteAsync(scenario, apple.Id));
        Assert.AreSequenceEqual([apple], await ListAsync(scenario));

        // The name is free again.
        await SaveAsync(scenario, new SavePresetDto { Name = "default" });
    }

    /// <summary>Spec 0021, requirement 28: also with the value 0. A preset and a series, after a restart of Host.</summary>
    [TestMethod]
    [DataRow("PercentOfCells", "1.5", 6)]
    [DataRow("Per10x10ByArea", "1.5", 6)]
    [DataRow("Per10x10BySide", "3", 6)]
    [DataRow("Per10x10BySide", "0", 0)]
    public async Task WayAndValueOfTheEnemiesAreKept(string way, string value, int count)
    {
        await using var scenario = await SeriesScenario.StartAsync(server, TestContext.CancellationToken);
        var number = decimal.Parse(value, System.Globalization.CultureInfo.InvariantCulture);
        var enemies = new EnemySettingsDto { Way = way, Value = number };
        var preset = await SaveAsync(scenario, new SavePresetDto { Name = "ways", Width = 20, Height = 20, Enemies = enemies });
        var series = await scenario.PostAsync(
            "/series", new StartSeriesDto { Episodes = 1, Width = 20, Height = 20, Enemies = enemies });
        Assert.AreEqual(HttpStatusCode.Created, series.Status, series.Text);
        await scenario.RestartAsync();

        var expected = NoEnemies with { Way = way, Value = number, Count = count };
        Assert.AreEqual(expected, preset.Enemies);
        Assert.AreEqual(expected, (await ListAsync(scenario)).Single(item => item.Name == "ways").Enemies);
        var id = JsonElement.Parse(series.Text).GetProperty("id").GetInt64();
        Assert.AreEqual(expected, (await scenario.GetAsync(id)).Enemies);
    }

    /// <summary>A text that PostgreSQL cannot store is the fault of the request, not a lost database.</summary>
    [TestMethod]
    [DataRow("""{"name":"a\u0000b"}""", "InvalidEpisodeSetup")]
    [DataRow("""{"name":"a\ud800"}""", "ValidationFailed")]
    [DataRow("""{"name":"\udc00a"}""", "ValidationFailed")]
    public async Task NameThatTheDatabaseCannotStoreIsNotValid(string json, string code)
    {
        await using var scenario = await SeriesScenario.StartAsync(server, TestContext.CancellationToken);
        var running = await scenario.BringToAsync("Running");
        using var content = new StringContent(json, System.Text.Encoding.UTF8, "application/json");

        using var response = await scenario.Host.Client.PostAsync("/api/presets", content, TestContext.CancellationToken);

        var text = await response.Content.ReadAsStringAsync(TestContext.CancellationToken);
        Assert.AreEqual(HttpStatusCode.BadRequest, response.StatusCode, text);
        Assert.AreEqual(code, JsonElement.Parse(text).GetProperty("code").GetString());
        Assert.AreSequenceEqual([Default], await ListAsync(scenario));
        Assert.AreEqual("Running", (await scenario.GetAsync(running.Id)).State);
    }

    /// <summary>What is not ASCII is stored, and its case is ignored too.</summary>
    [TestMethod]
    public async Task NameCanHaveEveryLetter()
    {
        await using var scenario = await SeriesScenario.StartAsync(server, TestContext.CancellationToken);

        var saved = await SaveAsync(scenario, new SavePresetDto { Name = "Карта 😀 'x'; --" });

        Assert.Contains(saved, await ListAsync(scenario));
        var answer = await scenario.PostAsync("/presets", new SavePresetDto { Name = "КАРТА 😀 'X'; --" });
        Assert.AreEqual((HttpStatusCode.Conflict, "PresetNameTaken"), (answer.Status, answer.Code));
    }

    [TestMethod]
    public async Task OneOfTwoSavesGetsTheLastPlace()
    {
        await using var scenario = await SeriesScenario.StartAsync(server, TestContext.CancellationToken);
        await FillAsync(scenario, 98);
        for (var round = 1; round <= Rounds; round++)
        {
            var answers = await RunTogetherAsync(
                scenario,
                () => TrySaveAsync(scenario, $"first {round}"),
                () => TrySaveAsync(scenario, $"second {round}"));

            Assert.AreSequenceEqual(
                [(HttpStatusCode.Created, null), (HttpStatusCode.Conflict, "PresetLimitReached")],
                answers.OrderBy(answer => answer.Status));
            var presets = await ListAsync(scenario);
            Assert.HasCount(100, presets);
            Assert.AreEqual(
                (HttpStatusCode.Conflict, "PresetLimitReached"), await TrySaveAsync(scenario, "one more"));
            var last = presets.Single(preset => preset.Name.EndsWith($" {round}", StringComparison.Ordinal));
            Assert.AreEqual((HttpStatusCode.NoContent, null), await DeleteAsync(scenario, last.Id));
        }
    }

    [TestMethod]
    public async Task OneOfTwoSavesGetsTheName()
    {
        await using var scenario = await SeriesScenario.StartAsync(server, TestContext.CancellationToken);
        for (var round = 1; round <= Rounds; round++)
        {
            var answers = await RunTogetherAsync(
                scenario,
                () => TrySaveAsync(scenario, $"Name {round}"),
                () => TrySaveAsync(scenario, $"nAME {round}"));

            Assert.AreSequenceEqual(
                [(HttpStatusCode.Created, null), (HttpStatusCode.Conflict, "PresetNameTaken")],
                answers.OrderBy(answer => answer.Status));
            Assert.HasCount(1 + round, await ListAsync(scenario));
        }
    }

    [TestMethod]
    public async Task OneOfTwoDeletionsLeavesTheLastPreset()
    {
        await using var scenario = await SeriesScenario.StartAsync(server, TestContext.CancellationToken);
        for (var round = 1; round <= Rounds; round++)
        {
            var first = (await ListAsync(scenario)).Single();
            var second = await SaveAsync(scenario, new SavePresetDto { Name = $"other {round}" });

            var answers = await RunTogetherAsync(
                scenario,
                () => DeleteAsync(scenario, first.Id),
                () => DeleteAsync(scenario, second.Id));

            Assert.AreSequenceEqual(
                [(HttpStatusCode.NoContent, null), (HttpStatusCode.Conflict, "LastPreset")],
                answers.OrderBy(answer => answer.Status));
            Assert.HasCount(1, await ListAsync(scenario));
        }
    }

    /// <summary>The other program has its own connection and no lock of ours, only its insert.</summary>
    [TestMethod]
    [DataRow("SHARED", 0, "PresetNameTaken")]
    [DataRow("OTHER", 98, "PresetLimitReached")]
    public async Task InsertOfAnotherConnectionIsSeenAfterItsCommit(string normalizedName, int filled, string code)
    {
        await using var scenario = await SeriesScenario.StartAsync(server, TestContext.CancellationToken);
        await FillAsync(scenario, filled);
        await using var other = await TestTransaction.BeginAsync(
            scenario.Database, GetInsert($"'{normalizedName}', '{normalizedName}'"), TestContext.CancellationToken);

        var save = TrySaveAsync(scenario, "shared");
        await scenario.WaitForBlockedAsync(HostLock);

        // A list does not wait for the change of another one.
        Assert.HasCount(1 + filled, await ListAsync(scenario));
        await other.CommitAsync(TestContext.CancellationToken);

        Assert.AreEqual((HttpStatusCode.Conflict, code), await save);
        Assert.HasCount(2 + filled, await ListAsync(scenario));
    }

    /// <summary>Both wait for the lock of the presets when they are let go.</summary>
    private async Task<T[]> RunTogetherAsync<T>(SeriesScenario scenario, params Func<Task<T>>[] requests)
    {
        await using var blocker = await TestTransaction.BeginAsync(scenario.Database, AnyLock, TestContext.CancellationToken);
        var answers = requests.Select(request => request()).ToArray();
        await SeriesHost.WaitUntilAsync(
            async () =>
            {
                var waiting = (await scenario.QueryAsync(
                    $"""
                    SELECT count(*)::text FROM pg_stat_activity
                    WHERE datname = current_database() AND wait_event_type = 'Lock' AND query LIKE '%{HostLock}%'
                    """)).Single();
                return (waiting == $"{requests.Length}", $"{waiting} of {requests.Length} requests wait.");
            },
            TestContext.CancellationToken);
        await blocker.RollbackAsync(TestContext.CancellationToken);
        return await Task.WhenAll(answers);
    }

    private static Task FillAsync(SeriesScenario scenario, int count) => scenario.ExecuteAsync(
        GetInsert("'p' || number, 'P' || number", $"generate_series(1, {count}) number"));

    private static string GetInsert(string names, string from = "(SELECT 1)") =>
        $"""
        INSERT INTO simulation.presets (name, normalized_name, actor_brain, actor_speed, vision_radius, max_turns,
            map_block_share_percent, map_height, map_width,
            map_enemy_count, map_enemy_distance, enemy_speed, enemy_vision_radius, enemy_brain, enemy_way, enemy_value)
        SELECT {names}, 1, 3, 5, 200, 20, 10, 10, 0, 5, 2, 5, 4, 1, 0 FROM {from}
        """;

    private static async Task<PresetDto> SaveAsync(SeriesScenario scenario, SavePresetDto preset)
    {
        var (status, text, _) = await scenario.PostAsync("/presets", preset);
        Assert.AreEqual(HttpStatusCode.Created, status, text);
        return JsonSerializer.Deserialize<PresetDto>(text, JsonSerializerOptions.Web)!;
    }

    private static async Task<(HttpStatusCode Status, string? Code)> TrySaveAsync(SeriesScenario scenario, string name)
    {
        var (status, _, code) = await scenario.PostAsync("/presets", new SavePresetDto { Name = name });
        return (status, code);
    }

    private static async Task<(HttpStatusCode Status, string? Code)> DeleteAsync(SeriesScenario scenario, long id)
    {
        using var response = await scenario.Host.Client.DeleteAsync($"/api/presets/{id}");
        return response.IsSuccessStatusCode
            ? (response.StatusCode, null)
            : (response.StatusCode, JsonElement.Parse(await response.Content.ReadAsStringAsync()).GetProperty("code").GetString());
    }

    private static Task<PresetDto[]> ListAsync(SeriesScenario scenario) => scenario.ReadAsync<PresetDto[]>("/presets");
}
