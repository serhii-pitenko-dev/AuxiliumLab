using System.Net;
using System.Text.Json;
using AiSandBox.Simulation.Contracts;
using Microsoft.Extensions.DependencyInjection;
using static AiSandBox.Host.UnitTests.SeriesApi;

namespace AiSandBox.Host.UnitTests;

/// <summary>
/// The requests of experiments and the JSON of their answers, without a database and without a trainer (spec 0022, requirements 4, 6,
/// 9 and 23).
/// </summary>
[TestClass]
public sealed class ExperimentsApiTests
{
    private const string Path = "/api/experiments";

    /// <summary>A valid row, for requests that are wrong elsewhere.</summary>
    private const string Row = """{"setting":"ExitReward","numbers":[1,2]}""";

    private static readonly DateTimeOffset Time = new(2027, 1, 1, 10, 0, 0, TimeSpan.Zero);

    public required TestContext TestContext { get; init; }

    /// <summary>
    /// AC-4: in every variant a setting is what it is in an ordinary training that has this value in its own field, and everything
    /// else is common.
    /// </summary>
    [TestMethod]
    [DataRow("BlockSharePercent", "", "3,50", """ "blockSharePercent":# """)]
    [DataRow("ActorSpeed", "", "1,2", """ "actorSpeed":# """)]
    [DataRow("VisionRadius", "", "1,10", """ "visionRadius":# """)]
    [DataRow("ThresholdPercent", "", "1,100", """ "thresholdPercent":# """)]
    [DataRow("LearningsPerPhase", """ "learns":"BothInTurns","enemies":{"count":1}, """, "1,9", """ "learningsPerPhase":# """)]
    [DataRow("ExitReward", "", "0.1,99.99", """ "exitReward":# """)]
    [DataRow("CaughtPenalty", """ "enemies":{"count":1}, """, "-1.5,0", """ "caughtPenalty":# """)]
    [DataRow("Penalty", "", "-1.5,0", """ "penalty":# """)]
    [DataRow("WallPenalty", "", "-0.0005,0", """ "wallPenalty":# """)]
    [DataRow("enemyvalue", """ "blockSharePercent":7, """, "1,9", """ "enemies":{"count":#} """)]
    [DataRow("EnemyValue", """ "enemies":{"way":"PercentOfCells","speed":1}, """, "0.5,1.25", """ "enemies":{"way":"PercentOfCells","speed":1,"value":#} """)]
    [DataRow("EnemyDistance", """ "enemies":{"count":2}, """, "3,9", """ "enemies":{"count":2,"distance":#} """)]
    [DataRow("EnemySpeed", """ "enemies":{"count":2}, """, "3,9", """ "enemies":{"count":2,"speed":#} """)]
    [DataRow("EnemyVisionRadius", """ "enemies":{"count":2}, """, "-1,9", """ "enemies":{"count":2,"visionRadius":#} """)]
    [DataRow("EnemyCatchReward", """ "learns":"Enemies","enemies":{"count":1},"enemyRewards":{"catchBonus":3}, """, "2,5", """ "enemyRewards":{"catchBonus":3,"catchReward":#} """)]
    [DataRow("EnemyCatchBonus", """ "learns":"Enemies","enemies":{"count":1}, """, "0,5", """ "enemyRewards":{"catchBonus":#} """)]
    [DataRow("EnemyExitPenalty", """ "learns":"Enemies","enemies":{"count":1}, """, "-2,-5", """ "enemyRewards":{"exitPenalty":#} """)]
    [DataRow("EnemyPenalty", """ "learns":"Enemies","enemies":{"count":1}, """, "-2,-5", """ "enemyRewards":{"penalty":#} """)]
    [DataRow("EnemyWallPenalty", """ "learns":"Enemies","enemies":{"count":1}, """, "-0.5,-0.0001", """ "enemyRewards":{"wallPenalty":#} """)]
    public async Task NumberIsThatOfAnOrdinaryTraining(string setting, string common, string numbers, string field)
    {
        var fake = new FakeExperiments();
        await using var host = new SeriesApi(fake.Register);

        await StartAsync(host, $$$"""
            {"variants":2,"training":{{{{common}}} "seed":4},"settings":[{"setting":"{{{setting}}}","numbers":[{{{numbers}}}]}]}
            """);

        var command = fake.Started!;
        Assert.AreEqual(setting, command.VaryingSettings.Single().ToString(), ignoreCase: true);
        Assert.AreEqual((4L, null, null), (command.Seed, command.Stages, command.RequestKey));
        var values = numbers.Split(',');
        Assert.HasCount(2, command.Variants);
        Assert.AreNotEqual(command.Variants[0], command.Variants[1]);
        for (var index = 0; index < values.Length; index++)
        {
            // The last one of two equal names in JSON counts.
            using var response = await host.SendAsync(
                HttpMethod.Post,
                "/api/trainings",
                Json($$"""{{{common}} {{field.Replace("#", values[index])}}}"""),
                TestContext.CancellationToken);
            Assert.AreEqual(HttpStatusCode.Created, response.StatusCode);
            Assert.AreEqual(fake.StartedTraining!.Settings, command.Variants[index].Settings);
        }
    }

    /// <summary>AC-5: a common radius or a row for it counts only for the variants without a model.</summary>
    [TestMethod]
    [DataRow(true, false)]
    [DataRow(true, true)]
    [DataRow(false, false)]
    [DataRow(false, true)]
    public async Task RadiusOfAModelIsItsOwn(bool ofHero, bool hasRow)
    {
        var fake = new FakeExperiments();
        await using var host = new SeriesApi(fake.Register);
        var (simple, common, settings) = ofHero
            ? ("Random", """ "learns":"Enemies","enemies":{"count":1} """, ("ActorBrain", "VisionRadius"))
            : ("Chaser", """ "learns":"Hero" """, ("EnemyBrain", "EnemyVisionRadius"));
        var radius = hasRow ? "" : """ "visionRadius":7 """;
        common = ofHero
            ? $"{common}{(hasRow ? "" : ",")}{radius}"
            : $$""" {{common}},"enemies":{"count":1{{(hasRow ? "" : ",")}}{{radius}}} """;
        var row = hasRow ? $$""" ,{"setting":"{{settings.Item2}}","numbers":[7,null,null]} """ : "";

        await StartAsync(host, $$$"""
            {"variants":3,"training":{{{{common}}}},"settings":[{"setting":"{{{settings.Item1}}}","brains":
            [{"brain":"{{{simple}}}"},{"brain":"trainedmodel","modelId":3},{"brain":"TrainedModel","modelId":5}]}{{{row}}}]}
            """);

        var side = ofHero ? ActorSide.Hero : ActorSide.Enemy;
        var variants = fake.Started!.Variants;
        Assert.AreEqual(7, variants[0].Settings.GetVisionRadius(side));
        Assert.AreSequenceEqual([false, true, true], variants.Select(variant => variant.UseRadiusOfModel));
        Assert.AreSequenceEqual(
            [null, 3L, 5L],
            variants.Select(variant => ofHero ? variant.Settings.ModelId : variant.Settings.Enemies.ModelId));
    }

    /// <summary>Requirement 4: a common radius of a side whose common brain is a model counts for no variant.</summary>
    [TestMethod]
    public async Task CommonRadiusNextToACommonModelIsNotUsed()
    {
        var fake = new FakeExperiments();
        await using var host = new SeriesApi(fake.Register);

        await StartAsync(host, """
            {"variants":2,"training":{"enemies":{"count":1,"brain":"TrainedModel","modelId":3,"visionRadius":7}},
            "settings":[{"setting":"ExitReward","numbers":[1,2]}]}
            """);

        Assert.IsTrue(fake.Started!.Variants.All(variant => variant.UseRadiusOfModel));
    }

    /// <summary>AC-11: everything that a stage omits is made once, with the values of variant 1.</summary>
    [TestMethod]
    public async Task OmittedPartsOfAStageAreThoseOfTheFirstVariant()
    {
        var fake = new FakeExperiments();
        await using var host = new SeriesApi(fake.Register);

        using var response = await host.SendAsync(
            HttpMethod.Post,
            Path,
            Json("""
                {"name":"Mine","variants":2,"training":{"enemies":{"speed":2},"stages":[{"width":150,"height":100},{"width":10,"height":10,"withEnemies":false}]},
                "settings":[{"setting":"EnemyValue","numbers":[5,50.00]}]}
                """),
            TestContext.CancellationToken,
            ("Idempotency-Key", "key"));

        Assert.AreEqual(HttpStatusCode.Created, response.StatusCode);
        Assert.AreEqual("/api/experiments/7", response.Headers.Location!.AbsolutePath);
        var command = fake.Started!;
        Assert.AreEqual(("Mine", "key"), (command.Name, command.RequestKey));
        Assert.AreSequenceEqual([new(150, 100, 10_000, 3000, true), new(10, 10, 10_000, 200)], command.Stages!);
        Assert.AreEqual(
            $$"""{"id":7,"name":"Mine","seed":{{command.Seed}}}""",
            await response.Content.ReadAsStringAsync(TestContext.CancellationToken));
    }

    /// <summary>AC-11 with the real command: without a key it refuses before it needs the database.</summary>
    [TestMethod]
    public async Task TurnsOfTheFirstVariantAreCheckedForAll()
    {
        await using var host = new SeriesApi();

        Assert.AreEqual(
            """
            training.stages[0].maxTurns: Variant 2: Stages[0].MaxTurns is 3000, which gives 309000 steps of all actors, but at most 100000 are possible.
            """,
            await GetErrorsAsync(host, Create(""), "InvalidEpisodeSetup"));
        Assert.AreEqual(
            """
            training.stages[0].maxTurns: Variant 2: The steps of all actors must be at most 100000, but are 100013.
            """,
            await GetErrorsAsync(host, Create(""","maxTurns":971""")));

        // All checks have passed: now the trainer is asked, which is off.
        await host.AssertFailedAsync(
            HttpMethod.Post,
            Path,
            Json(Create(""","maxTurns":970""")),
            HttpStatusCode.ServiceUnavailable,
            "TrainerNotAvailable",
            TestContext.CancellationToken);

        static string Create(string turns) => $$$"""
            {"variants":2,"training":{"actorSpeed":3,"enemies":{"speed":2},"stages":[{"width":150,"height":100{{{turns}}}}]},
            "settings":[{"setting":"EnemyValue","numbers":[5,50.00]}]}
            """;
    }

    /// <summary>AC-7 with the real command: the room is only checked there, and both the value and the stage get a path of the request.</summary>
    [TestMethod]
    public async Task ErrorsOfSimulationStandInTheRequestOfTheExperiment()
    {
        await using var host = new SeriesApi();

        Assert.AreEqual(
            """
            training.stages[1].enemyCount: Variants 2 and 3: Stages[1].EnemyCount is 9, which gives 9 enemies on a map of stage 2 with 10x10, but at most 8 are possible. The largest value there is 8.
            """,
            await GetErrorsAsync(
                host,
                """
                {"variants":3,"training":{"enemies":{"count":1,"distance":9},"stages":[{"width":20,"height":20,"maxTurns":100},{"width":10,"height":10,"maxTurns":100,"enemyCount":9}]},
                "settings":[{"setting":"Penalty","numbers":[-1,-1,-2]},{"setting":"BlockSharePercent","numbers":[0,20,20]}]}
                """,
                "InvalidEpisodeSetup"));
        var ofValue = await GetErrorsAsync(
            host,
            """
            {"variants":4,"training":{"enemies":{"distance":9},"stages":[{"width":10,"height":10,"maxTurns":100}]},
            "settings":[{"setting":"Penalty","numbers":[-1,-1,-2,-2]},{"setting":"EnemyValue","numbers":[1,40,2,50]}]}
            """,
            "InvalidEpisodeSetup");
        var lines = ofValue.Split('\n');
        Assert.HasCount(2, lines);
        Assert.StartsWith("settings[1].numbers[1]: Variants 2 and 4: Enemies.Count is 40, which gives 40 enemies on a map of stage 1", lines[0]);
        Assert.StartsWith("settings[1].numbers[3]: Variants 2 and 4: Enemies.Count is 40, which gives 40 enemies on a map of stage 1", lines[1]);
    }

    /// <summary>The list of requirement 9, and the values of the variants.</summary>
    [TestMethod]
    [DataRow("{}", "settings: Must have at least one setting that varies.\nvariants: 'Variants' must not be empty.")]
    [DataRow("""{"variants":2,"settings":[]}""", "settings: Must have at least one setting that varies.")]
    [DataRow("""{"variants":1,"settings":[#]}""", "variants: 'Variants' must be between 2 and 10. You entered 1.")]
    [DataRow("""{"variants":11,"settings":[#]}""", "variants: 'Variants' must be between 2 and 10. You entered 11.")]
    [DataRow(
        """{"variants":2,"name":" x","training":{"name":"y"},"settings":[#]}""",
        "name: Must not begin or end with a space.\n"
        + "training.name: Must be omitted: every training is called like the experiment, with the number of its variant.")]
    [DataRow("""{"variants":2,"settings":[#,null]}""", "settings[1]: Must be given.")]
    [DataRow("""{"variants":2,"settings":[#,{"setting":"exitreward","numbers":[1,2]}]}""", "settings[1].setting: Is already in another row.")]
    [DataRow("""{"variants":2,"settings":[{"setting":"ExitReward"}]}""", "settings[0].numbers: Must be given.")]
    [DataRow(
        """{"variants":2,"settings":[{"setting":"ExitReward","numbers":[1]}]}""",
        "settings[0].numbers: Must have one value for each of the 2 variants, but has 1.")]
    [DataRow(
        """{"variants":2,"settings":[{"setting":"ExitReward","numbers":[1,2,3]}]}""",
        "settings[0].numbers: Must have one value for each of the 2 variants, but has 3.")]
    [DataRow(
        """{"variants":2,"settings":[{"setting":"ExitReward","numbers":[1,null],"brains":[]}]}""",
        "settings[0].brains: Must be omitted for a setting that is no brain.\nsettings[0].numbers[1]: Must be given.")]
    [DataRow(
        """{"variants":2,"settings":[{"setting":"CaughtPenalty","numbers":[1,2]},{"setting":"EnemySpeed","numbers":[1,2]},{"setting":"ActorBrain"}]}""",
        "settings[0].setting: Has no meaning in this training and must be omitted.\n"
        + "settings[1].setting: Has no meaning in this training and must be omitted.\n"
        + "settings[2].setting: Has no meaning in this training and must be omitted.")]
    [DataRow(
        """{"variants":2,"training":{"exitReward":1},"settings":[#]}""", "training.exitReward: Must be omitted, because it varies.")]
    [DataRow(
        """{"variants":2,"training":{"enemies":{"count":0}},"settings":[{"setting":"EnemyValue","numbers":[1,2]}]}""",
        "training.enemies.count: Must be omitted, because it varies.")]
    [DataRow(
        """{"variants":2,"settings":[{"setting":"EnemyValue","numbers":[0,1.5]}]}""",
        "settings[0].numbers[0]: Must be above 0 in every variant.\nsettings[0].numbers[1]: Must be a whole number.")]
    [DataRow(
        """{"variants":3,"training":{"actorSpeed":11},"settings":[{"setting":"ExitReward","numbers":[1,0,0.123]}]}""",
        "settings[0].numbers[1]: 'Exit Reward' must be between 0.1 and 100. You entered 0.\n"
        + "settings[0].numbers[2]: Must have at most 2 decimals.\n"
        + "training.actorSpeed: 'Actor Speed' must be between 1 and 10. You entered 11.")]
    [DataRow(
        """{"variants":2,"settings":[{"setting":"ActorSpeed","numbers":[99999999999,2]}]}""",
        "settings[0].numbers[0]: 'Actor Speed' must be between 1 and 10. You entered 2147483647.")]
    [DataRow(
        """{"variants":4,"training":{"stages":[{"width":10,"height":10,"maxTurns":10000}]},"settings":[{"setting":"ActorSpeed","numbers":[2,3,1,3]}]}""",
        "training.stages[0].maxTurns: Variants 2 and 4: Turns x speed must be at most 20000, but is 30000.")]
    [DataRow(
        """{"variants":2,"training":{"enemies":{"count":1},"stages":[{"width":20,"height":9},{"width":9,"height":9}]},"settings":[{"setting":"EnemyDistance","numbers":[5,9]}]}""",
        "settings[0].numbers[1]: Is 9, but must be smaller than the width of every stage with enemies, and stage 2 has 9: set a "
        + "smaller distance, a wider stage, or a stage without enemies.")]
    [DataRow(
        """{"variants":3,"training":{"learns":"Enemies","enemies":{"count":1}},"settings":[{"setting":"ActorBrain","brains":[{"brain":"Chaser"},{"brain":"TrainedModel"},{}]}]}""",
        "settings[0].brains[2]: Must be given.")]
    [DataRow(
        """{"variants":2,"training":{"learns":"Enemies","enemies":{"count":1}},"settings":[{"setting":"ActorBrain","brains":[{"brain":"Chaser"},{"brain":"TrainedModel"}]}]}""",
        "settings[0].brains[0]: Must be one of: Random, GoRight, TrainedModel.\n"
        + "settings[0].brains[1]: Must be given with the brain TrainedModel.")]
    [DataRow(
        """
        {"variants":3,"training":{"learns":"Enemies","enemies":{"count":1}},"settings":[{"setting":"VisionRadius","numbers":[null,4,5]},
        {"setting":"ActorBrain","numbers":[1],"brains":[{"brain":"Random"},{"brain":"TrainedModel","modelId":1},{"brain":"Random"}]}]}
        """,
        "settings[0].numbers[0]: Must be given.\n"
        + "settings[0].numbers[1]: Must be null, because the variant plays with the radius of its model.\n"
        + "settings[1].numbers: Must be omitted for a brain.")]
    [DataRow(
        """{"variants":2,"training":{"enemies":{"count":1,"brain":"TrainedModel","modelId":1}},"settings":[{"setting":"EnemyVisionRadius","numbers":[null,null]}]}""",
        "settings[0].setting: Has no meaning, because every variant plays with the radius of its model.")]
    [DataRow(
        """{"variants":2,"training":{"learns":"Nobody"},"settings":[#]}""",
        "training.learns: Must be one of: Hero, Enemies, BothInTurns, BothAtOnce.")]
    public async Task WrongRequestsNameTheirFields(string body, string expected)
    {
        var fake = new FakeExperiments();
        await using var host = new SeriesApi(fake.Register);

        Assert.AreEqual(expected, await GetErrorsAsync(host, body.Replace("#", Row)));
        Assert.IsNull(fake.Started);
    }

    [TestMethod]
    public async Task UnknownSettingsAndUnreadableValuesAreRefused()
    {
        var fake = new FakeExperiments();
        await using var host = new SeriesApi(fake.Register);
        foreach (var setting in new[] { "\"Seed\"", "\"3\"", "\"\"", "null" })
        {
            await host.AssertInvalidAsync(
                HttpMethod.Post,
                Path,
                Json($$"""{"variants":2,"settings":[{"setting":{{setting}},"numbers":[1,2]}]}"""),
                ["settings[0].setting"],
                TestContext.CancellationToken);
        }

        await host.AssertInvalidAsync(
            HttpMethod.Post,
            Path,
            Json("""{"variants":2,"settings":[{"setting":"ExitReward","numbers":[1,"x"]}]}"""),
            ["settings[0].numbers[1]"],
            TestContext.CancellationToken);
        await host.AssertInvalidAsync(
            HttpMethod.Post,
            Path,
            Json($$"""{"variants":2,"settings":[{{string.Join(',', Enumerable.Repeat("{}", 21))}}]}"""),
            ["settings"],
            TestContext.CancellationToken);
        await host.AssertInvalidAsync(
            HttpMethod.Post,
            Path,
            Json($$"""{"variants":2,"settings":[{{Row}}]}"""),
            "ValidationFailed",
            ["idempotencyKey"],
            TestContext.CancellationToken,
            ("Idempotency-Key", "a b"));
        Assert.IsNull(fake.Started);
    }

    /// <summary>The limits of the number and of the name, and a repeated start.</summary>
    [TestMethod]
    public async Task LargestExperimentIsAcceptedAndARepeatedOneIs200()
    {
        var fake = new FakeExperiments { Creates = false };
        await using var host = new SeriesApi(fake.Register);
        var name = new string('a', 46);
        var body = $$"""
            {"name":"{{name}}","variants":10,"settings":[{"setting":"ExitReward","numbers":[1,1.00,3,4,5,6,7,8,9,10]}]}
            """;

        using var response = await host.SendAsync(HttpMethod.Post, Path, Json(body), TestContext.CancellationToken);

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        Assert.HasCount(10, fake.Started!.Variants);
        await host.AssertInvalidAsync(
            HttpMethod.Post, Path, Json(body.Replace(name, name + "a")), ["name"], TestContext.CancellationToken);
    }

    [TestMethod]
    public async Task PageAndListHaveEverythingThatIsShown()
    {
        var fake = new FakeExperiments();
        await using var host = new SeriesApi(fake.Register);

        using var page = JsonDocument.Parse(await host.GetAsync($"{Path}/3", TestContext.CancellationToken));
        var alone = await host.GetAsync("/api/trainings/12", TestContext.CancellationToken);

        var root = page.RootElement;
        Assert.AreEqual(
            """
            id=3 name="Exits" varyingSettings=["ExitReward","EnemyValue"] gameSettings=["EnemyValue"] created="2027-01-01T10:00:00+00:00"
            status={"state":"Running","variants":4,"left":2,"ended":1,"failed":1,"deleted":2} timeLeft={"seconds":420.5}
            """.ReplaceLineEndings(" "),
            string.Join(
                ' ',
                root.EnumerateObject().Where(item => item.Name != "variants").Select(item => $"{item.Name}={item.Value.GetRawText()}")));
        var variants = root.GetProperty("variants");
        Assert.AreSequenceEqual([2, 4], variants.EnumerateArray().Select(item => item.GetProperty("variant").GetInt32()));
        Assert.AreEqual(alone, variants[0].GetProperty("training").GetRawText());
        Assert.AreEqual(
            """{"id":3,"name":"Exits","variant":2}""",
            variants[0].GetProperty("training").GetProperty("experiment").GetRawText());

        Assert.AreEqual(
            """
            {"items":[{"id":3,"name":"Exits","varyingSettings":["ExitReward"],"created":"2027-01-01T10:00:00+00:00",
            "status":{"state":"Queued","variants":3,"left":3,"ended":0,"failed":0,"deleted":0}}],"total":9}
            """.ReplaceLineEndings(""),
            await host.GetAsync($"{Path}?skip=1&take=2", TestContext.CancellationToken));
        Assert.AreEqual((1, 2), fake.Page);
        await host.AssertInvalidAsync(HttpMethod.Get, $"{Path}?take=101", null, ["take"], TestContext.CancellationToken);
    }

    /// <summary>"No variant runs" and "not known yet" are different answers.</summary>
    [TestMethod]
    [DataRow(false, "null")]
    [DataRow(true, """{"seconds":null}""")]
    public async Task UnknownTimeIsNotNoTime(bool runs, string expected)
    {
        await using var host = new SeriesApi(new FakeExperiments
        {
            TimeLeft = runs ? new ExperimentTimeLeft(null) : null,
        }.Register);

        using var page = JsonDocument.Parse(await host.GetAsync($"{Path}/3", TestContext.CancellationToken));

        Assert.AreEqual(expected, page.RootElement.GetProperty("timeLeft").GetRawText());
    }

    [TestMethod]
    public async Task StopAndDeleteCallTheirCommands()
    {
        var fake = new FakeExperiments();
        await using var host = new SeriesApi(fake.Register);

        using var stopped = await host.SendAsync(HttpMethod.Post, $"{Path}/5/stop", null, TestContext.CancellationToken);
        Assert.AreEqual((HttpStatusCode.NoContent, 5L, null), (stopped.StatusCode, fake.Stopped, fake.Deleted));
        using var deleted = await host.SendAsync(HttpMethod.Delete, $"{Path}/6", null, TestContext.CancellationToken);
        Assert.AreEqual((HttpStatusCode.NoContent, 6L), (deleted.StatusCode, fake.Deleted));

        fake.Failure = new ExperimentNotFoundException(5);
        foreach (var (method, path) in new[]
            { (HttpMethod.Get, "/5"), (HttpMethod.Post, "/5/stop"), (HttpMethod.Delete, "/5") })
        {
            await host.AssertFailedAsync(
                method, Path + path, null, HttpStatusCode.NotFound, "ExperimentNotFound", TestContext.CancellationToken);
        }

        await host.AssertInvalidAsync(HttpMethod.Delete, $"{Path}/x", null, ["id"], TestContext.CancellationToken);
    }

    [TestMethod]
    public async Task ConflictsSayWhatIsInTheWay()
    {
        var fake = new FakeExperiments();
        await using var host = new SeriesApi(fake.Register);
        VariantInUse first = new(12, 1, "Exits v1", [3, 4], ["Large"], []), second = new(13, 2, "Mine", [], [], ["Next"]);
        const string firstJson =
            """{"trainingId":12,"variant":1,"name":"Exits v1","seriesIds":[3,4],"presetNames":["Large"],"trainingNames":[]}""";

        fake.Failure = new ExperimentInUseException(3, [first, second]);
        Assert.AreEqual(
            $$"""
            ExperimentInUse [{{firstJson}},{"trainingId":13,"variant":2,"name":"Mine","seriesIds":[],"presetNames":[],"trainingNames":["Next"]}]
            """,
            await GetConflictAsync(HttpMethod.Delete, $"{Path}/3", null, "variants"));
        fake.Failure = new ExperimentPartlyDeletedException(3, first);
        Assert.AreEqual(
            $"ExperimentPartlyDeleted [{firstJson}]", await GetConflictAsync(HttpMethod.Delete, $"{Path}/3", null, "variants"));
        fake.Failure = new ExperimentNameTakenException("Exits v2", isOfTraining: true);
        Assert.AreEqual(
            "ExperimentNameTaken \"Exits v2\" true",
            await GetConflictAsync(HttpMethod.Post, Path, $$"""{"variants":2,"settings":[{{Row}}]}""", "name", "isOfTraining"));

        async Task<string> GetConflictAsync(HttpMethod method, string path, string? body, params string[] fields)
        {
            using var response = await host.SendAsync(
                method, path, body is null ? null : Json(body), TestContext.CancellationToken);
            Assert.AreEqual(HttpStatusCode.Conflict, response.StatusCode);
            var problem = JsonElement.Parse(await response.Content.ReadAsStringAsync(TestContext.CancellationToken));
            return string.Join(
                ' ', [problem.GetProperty("code").GetString(), .. fields.Select(field => problem.GetProperty(field).GetRawText())]);
        }
    }

    [TestMethod]
    [DataRow("GET", "")]
    [DataRow("GET", "/3")]
    [DataRow("DELETE", "/3")]
    [DataRow("POST", "/3/stop")]
    public async Task WithoutADatabaseTheAnswerIsNotReady(string method, string path)
    {
        await using var host = new SeriesApi();

        await host.AssertFailedAsync(
            new HttpMethod(method),
            Path + path,
            null,
            HttpStatusCode.ServiceUnavailable,
            "DatabaseNotReady",
            TestContext.CancellationToken);
    }

    private async Task StartAsync(SeriesApi host, string body)
    {
        using var response = await host.SendAsync(HttpMethod.Post, Path, Json(body), TestContext.CancellationToken);
        Assert.AreEqual(
            HttpStatusCode.Created, response.StatusCode, await response.Content.ReadAsStringAsync(TestContext.CancellationToken));
    }

    /// <summary>A line for every field with its messages, in the order of the fields.</summary>
    private async Task<string> GetErrorsAsync(SeriesApi host, string body, string code = "ValidationFailed")
    {
        using var response = await host.SendAsync(HttpMethod.Post, Path, Json(body), TestContext.CancellationToken);
        var text = await response.Content.ReadAsStringAsync(TestContext.CancellationToken);
        Assert.AreEqual(HttpStatusCode.BadRequest, response.StatusCode, text);
        var problem = JsonElement.Parse(text);
        Assert.AreEqual(code, problem.GetProperty("code").GetString());
        return string.Join('\n', problem.GetProperty("errors").EnumerateObject()
            .OrderBy(field => field.Name, StringComparer.Ordinal)
            .Select(field => $"{field.Name}: {string.Join(" | ", field.Value.EnumerateArray().Select(item => item.GetString()))}"));
    }

    private sealed class FakeExperiments
        : IStartExperiment, IStopExperiment, IDeleteExperiment, IGetExperiment, IListExperiments, IGetTraining, IStartTraining
    {
        private static readonly TrainingProgress Training = new()
        {
            Id = 12,
            Name = "Mine",
            Experiment = new TrainingExperiment(3, "Exits", 2),
            State = TrainingState.Queued,
            Settings = new TrainingSettings(),
            Seed = 1,
            Stages = [],
            Trainer = null,
            Created = Time,
            Started = null,
            Ended = null,
            RunningSeconds = 0,
            SecondsPerEpisode = null,
            TimeLeft = null,
            Points = 0,
            ThresholdNotReached = false,
            Failure = null,
            Sides = [new LearningSideProgress(ActorSide.Hero, 0, HasUsableModel: false)],
            OpponentModel = null,
            Queue = null,
        };

        public StartExperimentCommand? Started { get; private set; }

        public StartTrainingCommand? StartedTraining { get; private set; }

        public long? Stopped { get; private set; }

        public long? Deleted { get; private set; }

        public (int Skip, int Take)? Page { get; private set; }

        public bool Creates { get; init; } = true;

        public ExperimentTimeLeft? TimeLeft { get; init; } = new(420.5);

        /// <summary>Thrown when it is set.</summary>
        public Exception? Failure { get; set; }

        public void Register(IServiceCollection services) => services
            .AddSingleton<IStartExperiment>(this)
            .AddSingleton<IStopExperiment>(this)
            .AddSingleton<IDeleteExperiment>(this)
            .AddSingleton<IGetExperiment>(this)
            .AddSingleton<IListExperiments>(this)
            .AddSingleton<IGetTraining>(this)
            .AddSingleton<IStartTraining>(this);

        public Task<StartedExperiment> ExecuteAsync(StartExperimentCommand command, CancellationToken cancellationToken)
        {
            Started = command;
            return Answer(new StartedExperiment(7, command.Name ?? "Made", command.Seed, Creates));
        }

        public Task<StartedTraining> ExecuteAsync(StartTrainingCommand command, CancellationToken cancellationToken)
        {
            StartedTraining = command;
            return Answer(new StartedTraining(8, "x", command.Seed, true));
        }

        Task IStopExperiment.ExecuteAsync(long id, CancellationToken cancellationToken)
        {
            Stopped = id;
            return Answer(true);
        }

        Task IDeleteExperiment.ExecuteAsync(long id, CancellationToken cancellationToken)
        {
            Deleted = id;
            return Answer(true);
        }

        Task<ExperimentProgress> IGetExperiment.ExecuteAsync(long id, CancellationToken cancellationToken) =>
            Answer(new ExperimentProgress
            {
                Id = id,
                Name = "Exits",
                VaryingSettings = [VaryingSetting.ExitReward, VaryingSetting.EnemyValue],
                Created = Time,
                Status = new ExperimentStatus(4, 0, 1, 0, 1),
                TimeLeft = TimeLeft,
                Variants = [new VariantProgress(2, Training), new VariantProgress(4, Training)],
            });

        Task<TrainingProgress> IGetTraining.ExecuteAsync(long id, CancellationToken cancellationToken) => Answer(Training);

        public Task<ExperimentList> ExecuteAsync(int skip, int take, CancellationToken cancellationToken)
        {
            Page = (skip, take);
            return Answer(new ExperimentList(
                [new ExperimentSummary(3, "Exits", [VaryingSetting.ExitReward], Time, new ExperimentStatus(3, 3, 0, 0, 0))], 9));
        }

        private Task<T> Answer<T>(T value) => Failure is null ? Task.FromResult(value) : Task.FromException<T>(Failure);
    }
}
