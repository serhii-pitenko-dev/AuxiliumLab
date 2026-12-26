using System.Net;
using System.Text.Json;
using AiSandBox.Api.Dtos;
using AiSandBox.Decision.Contracts;
using AiSandBox.Simulation.Contracts;
using Microsoft.Extensions.DependencyInjection;

namespace AiSandBox.IntegrationTests;

/// <summary>
/// Spec 0014, AC-12 and AC-17 for models of enemies: who may use them, their deletion, and two models of one training, with the
/// real database. A model is a file of one byte here: the action that it always chooses.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class ModelsOfBothSidesTests
{
    private const string Brain = "TrainedModel";
    private const int Radius = 3;
    private const byte Up = (byte)ActorAction.Up;
    private const byte Left = (byte)ActorAction.Left;

    /// <summary>What a deletion waits for, and what a start waits for.</summary>
    private const string DeletionLock = "FOR UPDATE";
    private const string StartLock = "FOR KEY SHARE";

    private static PostgresServer server = null!;

    public required TestContext TestContext { get; init; }

    private CancellationToken Token => TestContext.CancellationToken;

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

    /// <summary>Everything finds a model by id and side.</summary>
    [TestMethod]
    [DataRow("BothInTurns")]
    [DataRow("BothAtOnce")]
    public async Task EachSidePlaysItsOwnModelOfOneTraining(string mode)
    {
        await using var scenario = await StartAsync();
        var id = await TrainAsync(scenario, CreateJoint("Both", mode));
        Assert.AreSequenceEqual(
            [
                new ModelDto(id, "Both", ActorSides.Hero, Radius, SeesEnemies: true, TrainingFailed: false),
                new ModelDto(id, "Both", ActorSides.Enemy, Radius, SeesEnemies: true, TrainingFailed: false),
            ],
            (await scenario.ReadAsync<ModelDto[]>("/models")).OrderByDescending(model => model.Side));

        var series = await scenario.RunSeriesAsync(new StartSeriesDto
        {
            Episodes = 5,
            Seed = 3,
            MaxTurns = 5,
            Brain = Brain,
            ModelId = id,
            Enemies = new EnemySettingsDto { Count = 2, Brain = Brain, ModelId = id },
            Recording = new RecordingSettingsDto(),
        });
        Assert.AreEqual((id, "Both", Radius), (series.ModelId, series.ModelName, series.VisionRadius));
        Assert.AreEqual((id, "Both", Radius), (series.Enemies.ModelId, series.Enemies.ModelName, series.Enemies.VisionRadius));
        var actions = new HashSet<(bool, string)>();
        for (var episode = 1; episode <= 5; episode++)
        {
            var path = $"/series/{series.Id}/recordings/{episode}";
            var hero = (await scenario.ReadAsync<ViewedMapDto>($"{path}/state?step=0")).Objects.Single(item => item.Kind == "actor").Id;
            var steps = await scenario.ReadAsync<PagedListDto<ViewedStepDto>>($"{path}/steps?take=100");
            actions.UnionWith(steps.Items.Select(step => (step.Actor == hero, step.Action)));
        }

        Assert.AreSequenceEqual([(false, "left"), (true, "up")], actions.Order());

        // Cancel deletes both, and both names stay.
        await DeleteAsync(scenario, id, HttpStatusCode.NoContent);
        Assert.AreSequenceEqual(["0"], await scenario.QueryAsync("SELECT count(*)::text FROM simulation.trained_models"));
        series = await scenario.GetAsync(series.Id);
        Assert.AreEqual(
            ("Both", true, "Both", true),
            (series.ModelName, series.ModelDeleted, series.Enemies.ModelName, series.Enemies.ModelDeleted));
    }

    /// <summary>AC-17: one use of one of the two models is enough, and both stay then.</summary>
    [TestMethod]
    [DataRow("BothInTurns")]
    [DataRow("BothAtOnce")]
    public async Task PairIsInUseWhileOneOfItsModelsIs(string mode)
    {
        var trainer = new Trainer();
        await using var scenario = await StartAsync(trainer);
        var id = await TrainAsync(scenario, CreateJoint("Both", mode));
        foreach (var isHero in new[] { true, false })
        {
            var (heroBrain, heroModel) = isHero ? (Brain, (long?)id) : ("Random", null);
            var enemies = new EnemySettingsDto { Count = 1, Brain = isHero ? "Chaser" : Brain, ModelId = isHero ? null : id };
            var preset = Read<PresetDto>(await scenario.PostAsync(
                "/presets", new SavePresetDto { Name = "p", Brain = heroBrain, ModelId = heroModel, Enemies = enemies }));
            await AssertInUseAsync("[]", """["p"]""", "[]");
            using (await scenario.Host.Client.DeleteAsync($"/api/presets/{preset.Id}", Token))
            {
            }

            scenario.Brain.Holds = _ => true;
            var series = await scenario.StartSeriesAsync(new StartSeriesDto
            {
                Episodes = 2, Seed = 5, Brain = heroBrain, ModelId = heroModel, Enemies = enemies,
            });
            await AssertInUseAsync($"[{series.Id}]", "[]", "[]");
            Assert.AreEqual(HttpStatusCode.NoContent, await scenario.SendAsync(HttpMethod.Post, $"/{series.Id}/stop"));
            await AssertInUseAsync($"[{series.Id}]", "[]", "[]");
            scenario.Brain.Release();
            Assert.AreEqual(HttpStatusCode.NoContent, await scenario.SendAsync(HttpMethod.Delete, $"/{series.Id}"));
        }

        // Each side is the opponent of a training: the hero of the running one, the enemies of the waiting one.
        trainer.Holds = true;
        var running = Read<TrainingStartedDto>(
            await scenario.PostAsync("/trainings", CreateTraining("Running", enemiesLearn: true, id))).Id;
        var waiting = Read<TrainingStartedDto>(
            await scenario.PostAsync("/trainings", CreateTraining("Waiting", enemiesLearn: false, id))).Id;
        await AssertInUseAsync("[]", "[]", """["Running","Waiting"]""");
        await DeleteAsync(scenario, waiting, HttpStatusCode.NoContent);
        await AssertInUseAsync("[]", "[]", """["Running"]""");
        trainer.Holds = false;
        Assert.AreEqual("Completed", (await WaitForEndAsync(scenario, running)).State);
        waiting = Read<TrainingStartedDto>(
            await scenario.PostAsync("/trainings", CreateTraining("Second", enemiesLearn: false, id))).Id;
        Assert.AreEqual("Completed", (await WaitForEndAsync(scenario, waiting)).State);

        await DeleteAsync(scenario, id, HttpStatusCode.NoContent);
        var (first, second) = (
            await scenario.ReadAsync<TrainingDto>($"/trainings/{running}"), await scenario.ReadAsync<TrainingDto>($"/trainings/{waiting}"));
        Assert.AreEqual((id, "Both", true), (first.ModelId, first.ModelName, first.ModelDeleted));
        Assert.AreEqual((id, "Both", true), (second.Enemies.ModelId, second.Enemies.ModelName, second.Enemies.ModelDeleted));

        async Task AssertInUseAsync(string seriesIds, string presets, string trainings)
        {
            var problem = await DeleteAsync(scenario, id, HttpStatusCode.Conflict);
            Assert.AreEqual(
                ("ModelInUse", seriesIds, presets, trainings),
                (problem.GetProperty("code").GetString(), problem.GetProperty("seriesIds").GetRawText(),
                    problem.GetProperty("presetNames").GetRawText(), problem.GetProperty("trainingNames").GetRawText()));
            Assert.AreSequenceEqual(
                [$"{id} 1", $"{id} 2"],
                await scenario.QueryAsync(
                    "SELECT concat_ws(' ', training_id, side) FROM simulation.trained_models ORDER BY training_id, side"));
        }
    }

    /// <summary>
    /// AC-17: the hero has learned in both stages, the enemies never, or for the first time in the second one, where their model
    /// is damaged. Then the hero of the first stage stays alone.
    /// </summary>
    [TestMethod]
    [DataRow("BothInTurns", false)]
    [DataRow("BothInTurns", true)]
    [DataRow("BothAtOnce", false)]
    [DataRow("BothAtOnce", true)]
    public async Task SideThatHasNeverLearnedCannotBeChosen(string mode, bool isDamaged)
    {
        var trainer = new Trainer
        {
            GetLearnings = (stage, side) => side == ActorSide.Hero ? stage : isDamaged ? stage - 1 : 0,
            SecondModel = isDamaged ? () => [0] : null,
        };
        await using var scenario = await StartAsync(trainer);
        var command = CreateJoint("Both", mode);
        var id = Read<TrainingStartedDto>(await scenario.PostAsync(
            "/trainings", command with { Stages = [command.Stages![0], command.Stages[0]] })).Id;
        var training = await WaitForEndAsync(scenario, id);

        Assert.AreEqual(isDamaged ? ("Failed", "TrainerFailed", 2) : ("Completed", null, null),
            (training.State, training.Failure?.Code, training.Failure?.Stage));
        Assert.AreSequenceEqual(
            [
                new TrainingSideDto(ActorSides.Hero, isDamaged ? 1 : 2, HasUsableModel: true, SeesEnemies: true),
                new TrainingSideDto(ActorSides.Enemy, 0, HasUsableModel: false, SeesEnemies: true),
            ],
            training.Sides);
        Assert.AreSequenceEqual(
            [$"1 {(isDamaged ? 1 : 2)}"],
            await scenario.QueryAsync("SELECT concat_ws(' ', side, stage) FROM simulation.trained_models"));
        Assert.AreEqual(
            new ModelDto(id, "Both", ActorSides.Hero, Radius, SeesEnemies: true, TrainingFailed: isDamaged),
            (await scenario.ReadAsync<ModelDto[]>("/models")).Single());

        foreach (var (path, body) in CreateUses(null, id).Append(("/trainings", CreateTraining("x", enemiesLearn: false, id))))
        {
            var (status, text, _) = await scenario.PostAsync(path, body);
            Assert.AreEqual(HttpStatusCode.BadRequest, status, $"{path} {text}");
            Assert.AreSequenceEqual(
                ["enemies.modelId"],
                JsonElement.Parse(text).GetProperty("errors").EnumerateObject().Select(error => error.Name),
                text);
        }

        // The hero can be used all the same.
        trainer.GetLearnings = (_, _) => 1;
        await TrainAsync(scenario, CreateTraining("Against", enemiesLearn: true, id));
    }

    /// <summary>
    /// AC-17: the database refuses the model of one side in the second stage and would take that of the other. Then nothing of the
    /// stage is saved.
    /// </summary>
    [TestMethod]
    [DataRow("BothInTurns", 1)]
    [DataRow("BothInTurns", 2)]
    [DataRow("BothAtOnce", 1)]
    [DataRow("BothAtOnce", 2)]
    public async Task PairIsSavedAsAWholeOrNotAtAll(string mode, int refusedSide)
    {
        await using var scenario = await StartAsync(new Trainer { GetLearnings = (stage, _) => stage });
        await scenario.ExecuteAsync(
            $"""
            CREATE FUNCTION refuse_model() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN RAISE EXCEPTION 'planned'; END $$;
            CREATE TRIGGER refuse_model BEFORE UPDATE ON simulation.trained_models
                FOR EACH ROW WHEN (NEW.side = {refusedSide}) EXECUTE FUNCTION refuse_model()
            """);
        scenario.Brain.Know(1 ^ 0x547261696E696E67, 500);
        var command = CreateJoint("Both", mode);
        var id = Read<TrainingStartedDto>(await scenario.PostAsync(
            "/trainings", command with { Stages = [command.Stages![0], command.Stages[0]] })).Id;

        var training = await WaitForEndAsync(scenario, id);

        Assert.AreEqual(("Failed", 2), (training.State, training.Failure!.Stage));
        Assert.AreSequenceEqual(["Finished", "Running"], training.Stages.Select(stage => stage.State));
        Assert.IsTrue(training.Sides.All(side => side is { Learnings: 1, HasUsableModel: true }), $"{training}");
        Assert.AreSequenceEqual(
            ["1 1 1 1", "2 1 1 1"],
            await scenario.QueryAsync(
                """
                SELECT concat_ws(' ', side, stage, hero_model_stage, enemy_model_stage) FROM simulation.trained_models
                JOIN simulation.trainings ON id = training_id ORDER BY side
                """));
    }

    /// <summary>AC-12 and AC-3: every place that takes a model of the enemies refuses one of the hero, and the other way round.</summary>
    [TestMethod]
    public async Task ModelOfTheOtherSideOrWithAnotherRadiusIsRefusedEverywhere()
    {
        await using var scenario = await StartAsync();
        var hero = await TrainAsync(scenario, "Runner", enemiesLearn: false);
        var enemies = await TrainAsync(scenario, "Hunters", enemiesLearn: true);

        foreach (var (heroModel, enemyModel, field) in new (long?, long?, string)[]
        {
            (enemies, null, "modelId"), (null, hero, "enemies.modelId"), (enemies, enemies, "modelId"), (hero, hero, "enemies.modelId"),
            (null, 99, "enemies.modelId"),
        })
        {
            foreach (var (path, body) in CreateUses(heroModel, enemyModel))
            {
                await AssertRefusedAsync(path, body, field);
            }
        }

        foreach (var (path, body) in CreateUses(null, enemies, Radius + 1))
        {
            await AssertRefusedAsync(path, body, "enemies.visionRadius");
        }

        // The opponent of a training. Its own side learns, so it has only one place for a model.
        await AssertRefusedAsync("/trainings", CreateTraining("x", enemiesLearn: false, hero), "enemies.modelId");
        await AssertRefusedAsync("/trainings", CreateTraining("x", enemiesLearn: true, enemies), "modelId");
        await AssertRefusedAsync("/trainings", CreateTraining("x", enemiesLearn: true, 99), "modelId");
        var otherRadius = CreateTraining("x", enemiesLearn: false, enemies);
        await AssertRefusedAsync(
            "/trainings",
            otherRadius with { Enemies = otherRadius.Enemies! with { VisionRadius = Radius + 1 } },
            "enemies.visionRadius");
        await AssertRefusedAsync(
            "/trainings", CreateTraining("x", enemiesLearn: true, hero) with { VisionRadius = Radius + 1 }, "visionRadius");

        Assert.AreSequenceEqual(
            ["2 0 1"],
            await scenario.QueryAsync("SELECT concat_ws(' ', (SELECT count(*) FROM simulation.trainings), "
                + "(SELECT count(*) FROM simulation.series), (SELECT count(*) FROM simulation.presets))"));

        async Task AssertRefusedAsync(string path, object body, string field)
        {
            var (status, text, _) = await scenario.PostAsync(path, body);
            Assert.AreEqual(HttpStatusCode.BadRequest, status, $"{path} {text}");
            Assert.AreSequenceEqual(
                [field], JsonElement.Parse(text).GetProperty("errors").EnumerateObject().Select(error => error.Name), text);
        }
    }

    /// <summary>A model of enemies in a stopped series, a preset, and as the opponent of a running and of a waiting training.</summary>
    [TestMethod]
    public async Task ModelInUseNamesEveryUserAndEndedOnesKeepItsName()
    {
        var trainer = new Trainer();
        await using var scenario = await StartAsync(trainer);
        var enemies = await TrainAsync(scenario, "Hunters", enemiesLearn: true);
        var ended = Read<TrainingStartedDto>(
            await scenario.PostAsync("/trainings", CreateTraining("Ended", enemiesLearn: false, enemies))).Id;
        await WaitForEndAsync(scenario, ended);

        scenario.Brain.Holds = _ => true;
        var series = await scenario.StartSeriesAsync(new StartSeriesDto
        {
            Episodes = 2, Seed = 5, Enemies = new EnemySettingsDto { Count = 1, Brain = Brain, ModelId = enemies },
        });
        await AssertInUseAsync($"[{series.Id}]", "[]", "[]");
        Assert.AreEqual(HttpStatusCode.NoContent, await scenario.SendAsync(HttpMethod.Post, $"/{series.Id}/stop"));
        var preset = Read<PresetDto>(await scenario.PostAsync(
            "/presets", new SavePresetDto { Name = "p", Enemies = new() { Count = 1, Brain = Brain, ModelId = enemies } }));
        trainer.Holds = true;
        var running = Read<TrainingStartedDto>(
            await scenario.PostAsync("/trainings", CreateTraining("Running", enemiesLearn: false, enemies))).Id;
        await trainer.Held.WaitAsync(Token);
        var waiting = Read<TrainingStartedDto>(
            await scenario.PostAsync("/trainings", CreateTraining("Waiting", enemiesLearn: false, enemies))).Id;

        await AssertInUseAsync($"[{series.Id}]", """["p"]""", """["Running","Waiting"]""");
        scenario.Brain.Release();
        Assert.AreEqual(HttpStatusCode.NoContent, await scenario.SendAsync(HttpMethod.Delete, $"/{series.Id}"));
        await AssertInUseAsync("[]", """["p"]""", """["Running","Waiting"]""");
        using (await scenario.Host.Client.DeleteAsync($"/api/presets/{preset.Id}", Token))
        {
        }

        await DeleteAsync(scenario, waiting, HttpStatusCode.NoContent);
        await AssertInUseAsync("[]", "[]", """["Running"]""");
        await DeleteAsync(scenario, running, HttpStatusCode.NoContent);
        await DeleteAsync(scenario, enemies, HttpStatusCode.NoContent);

        await scenario.RestartAsync();
        var training = await scenario.ReadAsync<TrainingDto>($"/trainings/{ended}");
        Assert.AreEqual(
            (Brain, enemies, "Hunters", true),
            (training.Enemies.Brain, training.Enemies.ModelId, training.Enemies.ModelName, training.Enemies.ModelDeleted));
        Assert.IsTrue(training.HasUsableModel, "Its own model does not need that of the opponent.");

        async Task AssertInUseAsync(string seriesIds, string presets, string trainings)
        {
            var problem = await DeleteAsync(scenario, enemies, HttpStatusCode.Conflict);
            Assert.AreEqual(
                ("ModelInUse", seriesIds, presets, trainings),
                (problem.GetProperty("code").GetString(), problem.GetProperty("seriesIds").GetRawText(),
                    problem.GetProperty("presetNames").GetRawText(), problem.GetProperty("trainingNames").GetRawText()));
        }
    }

    /// <summary>
    /// What another connection is about to save uses the model of the enemies. The deletion waits for it and then finds it. The
    /// rows of the test get the id of the model, whatever they were before.
    /// </summary>
    [TestMethod]
    [DataRow("series", DeletionLock)]
    [DataRow("trainings", DeletionLock)]
    [DataRow("presets", "LOCK TABLE simulation.presets")]
    public async Task DeletionWaitsForWhatIsAboutToUseTheModel(string table, string lockOfHost)
    {
        await using var scenario = await StartAsync();
        var model = await TrainAsync(scenario, "Hunters", enemiesLearn: true);
        var other = await TrainAsync(scenario, "Other", enemiesLearn: false);
        await SavedRows.InsertSeriesAsync(scenario, [], state: 3, left: 1);
        var change = table switch
        {
            "series" => $"UPDATE simulation.series SET enemy_brain = 3, enemy_model_id = {model}",
            "presets" => $"UPDATE simulation.presets SET enemy_brain = 3, enemy_model_id = {model}",
            _ => $"UPDATE simulation.trainings SET state = 1, ended = NULL, enemy_brain = 3, enemy_model_id = {model} WHERE id = {other}",
        };
        await using var transaction = await TestTransaction.BeginAsync(
            scenario.Database,
            (table == "presets"
                ? "LOCK TABLE simulation.presets IN SHARE ROW EXCLUSIVE MODE;"
                : $"SELECT 1 FROM simulation.trainings WHERE id = {model} FOR KEY SHARE;") + change,
            Token);

        var deletion = DeleteAsync(scenario, model, HttpStatusCode.Conflict);
        await scenario.WaitForBlockedAsync(lockOfHost);
        await transaction.CommitAsync(Token);

        var problem = await deletion;
        Assert.AreEqual(
            (table == "series" ? 1 : 0, table == "presets" ? 1 : 0, table == "trainings" ? 1 : 0),
            (problem.GetProperty("seriesIds").GetArrayLength(), problem.GetProperty("presetNames").GetArrayLength(),
                problem.GetProperty("trainingNames").GetArrayLength()));
        Assert.IsTrue((await scenario.ReadAsync<ModelDto[]>("/models")).Any(item => item.Id == model));
    }

    /// <summary>The other order: what is new waits for the deletion and finds no model afterwards.</summary>
    [TestMethod]
    [DataRow("/series")]
    [DataRow("/presets")]
    [DataRow("/trainings")]
    public async Task StartWaitsForTheDeletion(string path)
    {
        await using var scenario = await StartAsync();
        var model = await TrainAsync(scenario, "Hunters", enemiesLearn: true);
        await using var transaction = await TestTransaction.BeginAsync(
            scenario.Database, $"DELETE FROM simulation.trainings WHERE id = {model}", Token);

        var request = scenario.PostAsync(path, CreateUse(path, model));
        await scenario.WaitForBlockedAsync(StartLock);
        await transaction.CommitAsync(Token);

        var (status, text, _) = await request;
        Assert.AreEqual(HttpStatusCode.BadRequest, status, text);
        Assert.IsTrue(JsonElement.Parse(text).GetProperty("errors").TryGetProperty("enemies.modelId", out _), text);
    }

    /// <summary>
    /// The model of the hero has the higher id here. While the start waits for the lower one it has no lock on the higher one, so
    /// two starts and a deletion can never wait for each other in a circle.
    /// </summary>
    [TestMethod]
    [DataRow("/series")]
    [DataRow("/presets")]
    public async Task ModelsAreLockedInTheOrderOfTheirIds(string path)
    {
        await using var scenario = await StartAsync();
        var enemies = await TrainAsync(scenario, "Hunters", enemiesLearn: true);
        var hero = await TrainAsync(scenario, "Runner", enemiesLearn: false);
        Assert.IsLessThan(hero, enemies);
        await using var first = await TestTransaction.BeginAsync(
            scenario.Database, $"SELECT 1 FROM simulation.trainings WHERE id = {enemies} FOR UPDATE", Token);

        scenario.Brain.Know(6, 1);
        var request = scenario.PostAsync(path, path == "/series"
            ? new StartSeriesDto
            {
                Episodes = 1, Seed = 6, MaxTurns = 1, Brain = Brain, ModelId = hero,
                Enemies = new() { Count = 1, Brain = Brain, ModelId = enemies },
            }
            : new SavePresetDto
            {
                Name = "x", Brain = Brain, ModelId = hero, Enemies = new() { Count = 1, Brain = Brain, ModelId = enemies },
            });
        await scenario.WaitForBlockedAsync(StartLock);
        await using (var second = await TestTransaction.BeginAsync(
            scenario.Database, $"SELECT 1 FROM simulation.trainings WHERE id = {hero} FOR UPDATE NOWAIT", Token))
        {
            await second.RollbackAsync(Token);
        }

        await first.RollbackAsync(Token);
        var (status, text, _) = await request;
        Assert.AreEqual(HttpStatusCode.Created, status, text);
    }

    /// <summary>AC-17: of a cancel and a start at the same time exactly one succeeds, whichever comes first.</summary>
    [TestMethod]
    [DataRow("/series", false)]
    [DataRow("/trainings", false)]
    [DataRow("/presets", false)]
    [DataRow("/series", true, DisplayName = "/series with both models of one training")]
    public async Task OfACancelAndAStartAtTheSameTimeOneSucceeds(string path, bool isPair)
    {
        const int rounds = 12;
        var trainer = new Trainer();
        await using var scenario = await StartAsync(trainer);
        scenario.Brain.Know(7, 1);
        var started = 0;
        for (var round = 0; round < rounds; round++)
        {
            var model = isPair
                ? await TrainAsync(scenario, CreateJoint($"Both {round}", round % 2 == 0 ? "BothInTurns" : "BothAtOnce"))
                : await TrainAsync(scenario, $"Hunters {round}", enemiesLearn: true);
            var use = CreateUse(path, model, $"x {round}");
            if (isPair)
            {
                use = (StartSeriesDto)use with { Brain = Brain, ModelId = model };
            }

            scenario.Brain.Holds = _ => true;
            trainer.Holds = true;

            // Each of them is sometimes a little earlier.
            async Task<HttpStatusCode> StartAsync()
            {
                await Task.Delay(round % 4 == 1 ? 3 : 0, Token);
                return (await scenario.PostAsync(path, use)).Status;
            }

            async Task<HttpStatusCode> CancelAsync()
            {
                await Task.Delay(round % 4 == 3 ? 3 : 0, Token);
                using var response = await scenario.Host.Client.DeleteAsync($"/api/trainings/{model}", Token);
                return response.StatusCode;
            }

            var start = StartAsync();
            var cancel = CancelAsync();
            var answers = (await start, await cancel);
            Assert.IsTrue(
                answers is (HttpStatusCode.Created, HttpStatusCode.Conflict) or (HttpStatusCode.BadRequest, HttpStatusCode.NoContent),
                $"Round {round}: {answers}");
            var isStarted = answers.Item1 == HttpStatusCode.Created;
            started += isStarted ? 1 : 0;
            Assert.AreEqual(isStarted, (await scenario.ReadAsync<ModelDto[]>("/models")).Any(item => item.Id == model));

            // The next training needs the queue.
            trainer.Holds = false;
            scenario.Brain.Release();
            await SeriesHost.WaitUntilAsync(
                async () => ((await scenario.QueryAsync("""
                    SELECT ((SELECT count(*) FROM simulation.series WHERE state IN (1, 2))
                        + (SELECT count(*) FROM simulation.trainings WHERE state IN (1, 2)))::text
                    """)).Single() == "0", "The queue does not become empty."),
                Token);
        }

        TestContext.WriteLine($"{started} of {rounds} starts were first");
    }

    [TestMethod]
    [DataRow("DELETE FROM simulation.trained_models", DisplayName = "lost")]
    [DataRow("UPDATE simulation.trained_models SET onnx = '\\x00'", DisplayName = "damaged")]
    public async Task LostOpponentFailsItsTrainingAndTheNextOneRuns(string damage)
    {
        var trainer = new Trainer();
        await using var scenario = await StartAsync(trainer);
        var hero = await TrainAsync(scenario, "Runner", enemiesLearn: false);
        await scenario.ExecuteAsync(damage);
        var before = trainer.Opened;

        var id = Read<TrainingStartedDto>(
            await scenario.PostAsync("/trainings", CreateTraining("Against", enemiesLearn: true, hero))).Id;
        var next = Read<TrainingStartedDto>(
            await scenario.PostAsync("/trainings", CreateTraining("Next", enemiesLearn: true))).Id;

        var failed = await WaitForEndAsync(scenario, id);
        Assert.AreEqual(
            ("Failed", "EngineFailed", null, false),
            (failed.State, failed.Failure!.Code, failed.Failure.Stage, failed.HasUsableModel));
        Assert.HasCount(32, failed.Failure.TraceId!);
        Assert.AreEqual("Completed", (await WaitForEndAsync(scenario, next)).State);

        // The log entry comes after the saved state, but before the next training.
        Assert.IsTrue(scenario.Events.Any(entry =>
            entry.Exception is not null && entry.RenderMessage(null).Contains($"Training {id}", StringComparison.Ordinal)));
        Assert.AreEqual(before + 1, trainer.Opened, "The trainer was not asked for the failed one.");
    }

    /// <summary>
    /// AC-17 for one side: the models of the enemies in the second stage are damaged, or the trainer gives something else. The
    /// training keeps the model of the first stage and the queue goes on.
    /// </summary>
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task FailureInTheSecondStageKeepsTheModelOfTheEnemies(bool isDamaged)
    {
        var trainer = new Trainer { SecondModel = () => isDamaged ? [0] : throw new TrainerFailedException("planned", "planned") };
        await using var scenario = await StartAsync(trainer);
        scenario.Brain.Know(1 ^ 0x547261696E696E67, 500);
        var training = CreateTraining("Hunters", enemiesLearn: true);
        var id = Read<TrainingStartedDto>(await scenario.PostAsync(
            "/trainings", training with { Stages = [training.Stages![0], training.Stages[0]] })).Id;
        var next = Read<TrainingStartedDto>(
            await scenario.PostAsync("/trainings", CreateTraining("Next", enemiesLearn: true))).Id;

        Assert.AreEqual("Completed", (await WaitForEndAsync(scenario, next)).State);
        var failed = await WaitForEndAsync(scenario, id);
        Assert.AreEqual(
            ("Failed", "TrainerFailed", 2, true),
            (failed.State, failed.Failure!.Code, failed.Failure.Stage, failed.HasUsableModel));
        Assert.AreEqual(isDamaged ? null : "planned", failed.Failure.TrainerText);
        Assert.AreSequenceEqual(
            [$"{id} 2 1 1"],
            await scenario.QueryAsync(
                "SELECT concat_ws(' ', id, side, stage, enemy_model_stage) FROM simulation.trainings "
                + $"JOIN simulation.trained_models ON training_id = id WHERE id = {id} AND onnx = '\\x{Left:x2}'"));
        Assert.AreEqual(
            new ModelDto(id, "Hunters", ActorSides.Enemy, Radius, SeesEnemies: true, TrainingFailed: true),
            (await scenario.ReadAsync<ModelDto[]>("/models")).Single(model => model.Id == id));
    }

    private Task<SeriesScenario> StartAsync(Trainer? trainer = null) => SeriesScenario.StartAsync(
        server,
        Token,
        configure: services =>
        {
            services.AddSingleton<ITrainer>(trainer ?? new Trainer());
            services.AddSingleton<IModelEvaluatorFactory>(new OneActionFactory());
        });

    /// <param name="opponent">The model that the other side plays with.</param>
    private static StartTrainingDto CreateTraining(string name, bool enemiesLearn, long? opponent = null) => new()
    {
        Name = name,
        Learns = enemiesLearn ? "Enemies" : "Hero",
        VisionRadius = enemiesLearn ? null : Radius,
        Brain = enemiesLearn && opponent is not null ? Brain : null,
        ModelId = enemiesLearn ? opponent : null,
        Seed = 1,
        Enemies = new EnemySettingsDto
        {
            Count = 1,
            VisionRadius = enemiesLearn ? Radius : null,
            Brain = !enemiesLearn && opponent is not null ? Brain : null,
            ModelId = enemiesLearn ? null : opponent,
        },
        Stages = [new StartTrainingStageDto { Width = 10, Height = 10, Episodes = 100, MaxTurns = 1 }],
    };

    private static StartTrainingDto CreateJoint(string name, string mode) => new()
    {
        Name = name,
        Learns = mode,
        LearningsPerPhase = mode == "BothInTurns" ? 1 : null,
        VisionRadius = Radius,
        Seed = 1,
        Enemies = new EnemySettingsDto { Count = 1, VisionRadius = Radius },
        Stages = [new StartTrainingStageDto { Width = 10, Height = 10, Episodes = 100, MaxTurns = 1 }],
    };

    private static object CreateUse(string path, long enemyModel, string name = "x") => path switch
    {
        "/trainings" => CreateTraining(name, enemiesLearn: false, enemyModel),
        "/series" => new StartSeriesDto
        {
            Episodes = 1, Seed = 7, MaxTurns = 1, Enemies = new() { Count = 1, Brain = Brain, ModelId = enemyModel },
        },
        _ => new SavePresetDto { Name = name, Enemies = new() { Count = 1, Brain = Brain, ModelId = enemyModel } },
    };

    private static (string Path, object Body)[] CreateUses(long? heroModel, long? enemyModel, int? enemyRadius = null)
    {
        var heroBrain = heroModel is null ? "Random" : Brain;
        var enemies = new EnemySettingsDto
        {
            Count = 1, Brain = enemyModel is null ? "Chaser" : Brain, ModelId = enemyModel, VisionRadius = enemyRadius,
        };
        return
        [
            ("/series", new StartSeriesDto { Episodes = 1, Brain = heroBrain, ModelId = heroModel, Enemies = enemies }),
            ("/live-runs", new StartLiveRunDto { Brain = heroBrain, ModelId = heroModel, Enemies = enemies }),
            ("/presets", new SavePresetDto { Name = "x", Brain = heroBrain, ModelId = heroModel, Enemies = enemies }),
        ];
    }

    private Task<long> TrainAsync(SeriesScenario scenario, string name, bool enemiesLearn) =>
        TrainAsync(scenario, CreateTraining(name, enemiesLearn));

    private async Task<long> TrainAsync(SeriesScenario scenario, StartTrainingDto training)
    {
        scenario.Brain.Know(1 ^ 0x547261696E696E67, 500);
        var id = Read<TrainingStartedDto>(await scenario.PostAsync("/trainings", training)).Id;
        Assert.AreEqual("Completed", (await WaitForEndAsync(scenario, id)).State);
        return id;
    }

    private async Task<TrainingDto> WaitForEndAsync(SeriesScenario scenario, long id)
    {
        TrainingDto training = null!;
        await SeriesHost.WaitUntilAsync(
            async () =>
            {
                training = await scenario.ReadAsync<TrainingDto>($"/trainings/{id}");
                return (training.Ended is not null, $"Last seen: {training}");
            },
            Token);
        return training;
    }

    private async Task<JsonElement> DeleteAsync(SeriesScenario scenario, long id, HttpStatusCode expected)
    {
        using var response = await scenario.Host.Client.DeleteAsync($"/api/trainings/{id}", Token);
        var text = await response.Content.ReadAsStringAsync(Token);
        Assert.AreEqual(expected, response.StatusCode, text);
        return text.Length == 0 ? default : JsonElement.Parse(text);
    }

    private static T Read<T>((HttpStatusCode Status, string Text, string? Code) answer)
    {
        Assert.AreEqual(HttpStatusCode.Created, answer.Status, answer.Text);
        return JsonSerializer.Deserialize<T>(answer.Text, JsonSerializerOptions.Web)!;
    }

    /// <summary>The byte of the file is the action. 0 is no action, so such a file is damaged.</summary>
    private sealed class OneActionFactory : IModelEvaluatorFactory
    {
        public IModelEvaluator Load(byte[] onnx) =>
            onnx is [> 0 and <= 9 and var action] ? new Evaluator(action) : throw new ModelUnreadableException("planned");

        private sealed class Evaluator(byte action) : IModelEvaluator
        {
            /// <summary>Of version 2 with the radius 3.</summary>
            public int InputSize => (7 * 7 * 7) + 6;

            public void Evaluate(ReadOnlySpan<float> input, Span<float> logits)
            {
                logits.Clear();
                logits[action - 1] = 1000;
            }

            public void Dispose()
            {
            }
        }
    }

    private sealed class Trainer : ITrainer
    {
        private TaskCompletionSource held = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private volatile bool holds;

        /// <summary>Whether the next stages wait at their start. False lets those go on that wait.</summary>
        public bool Holds
        {
            get => holds;
            set
            {
                holds = value;
                if (!value)
                {
                    held = new(TaskCreationOptions.RunContinuationsAsynchronously);
                }
            }
        }

        /// <summary>The model of the enemies in the second stage of a training. Null: a good one.</summary>
        public Func<byte[]>? SecondModel { get; init; }

        /// <summary>From the number of the stage and the side to how often this has learned at its end.</summary>
        public Func<int, ActorSide, int> GetLearnings { get; set; } = (_, _) => 1;

        /// <summary>A stage waits.</summary>
        public Task Held => held.Task;

        public int Opened { get; private set; }

        public Task<TrainerStatus> GetStatusAsync(CancellationToken cancellationToken) =>
            Task.FromResult(new TrainerStatus(IsReachable: true, IsBusy: false));

        public Task<ITrainerSession> OpenAsync(TrainerStart start, CancellationToken cancellationToken)
        {
            Opened++;
            return Task.FromResult<ITrainerSession>(new Session(this, [.. start.Sides.Select(item => item.Side)]));
        }

        private sealed class Session(Trainer trainer, ActorSide[] sides) : ITrainerSession
        {
            private int stages;

            public TrainerStarted Start { get; } = new(new Dictionary<string, string>(), new Dictionary<string, string>());

            public async Task<TrainerActions> StartStageAsync(
                TrainerStage stage, IReadOnlyList<DecidingActor> deciders, CancellationToken cancellationToken)
            {
                stages++;
                while (trainer.Holds)
                {
                    trainer.held.TrySetResult();
                    await Task.Delay(5, cancellationToken);
                }

                return Choose(deciders);
            }

            public Task<TrainerActions> StepAsync(TrainerStep gameSteps, CancellationToken cancellationToken) =>
                Task.FromResult(Choose(gameSteps.Deciders));

            public Task<TrainerModels> FinishStageAsync(TrainerStep gameSteps, CancellationToken cancellationToken) =>
                Task.FromResult(new TrainerModels(
                    sides.ToDictionary(side => side, CreateModel),
                    sides.ToDictionary(side => side, side => trainer.GetLearnings(stages, side)),
                    sides.Where(side => trainer.GetLearnings(stages, side) > GetLearningsBefore(side))
                        .ToDictionary(side => side, _ => new LearningFigures(256, 0.5, 0.25))));

            public ValueTask DisposeAsync() => ValueTask.CompletedTask;

            private byte[] CreateModel(ActorSide side) => stages == 2 && side == ActorSide.Enemy && trainer.SecondModel is { } create
                ? create()
                : [side == ActorSide.Hero ? Up : Left];

            private TrainerActions Choose(IReadOnlyList<DecidingActor> deciders) => new(
                [.. deciders.Select(_ => ActorAction.Up)],
                sides.ToDictionary(side => side, GetLearningsBefore),
                new Dictionary<ActorSide, LearningFigures>());

            private int GetLearningsBefore(ActorSide side) => stages == 1 ? 0 : trainer.GetLearnings(stages - 1, side);
        }
    }
}
