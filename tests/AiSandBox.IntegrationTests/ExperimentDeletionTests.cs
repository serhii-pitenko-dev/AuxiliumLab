using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AiSandBox.Api.Dtos;

namespace AiSandBox.IntegrationTests;

/// <summary>
/// Spec 0022, AC-16 to AC-18: stop and delete of an experiment through the API with the real database, against other commands and
/// other transactions. The trainer is in memory.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class ExperimentDeletionTests
{
    private const string TrainedModel = "TrainedModel";

    /// <summary>What the statements of Host wait for.</summary>
    private const string PresetLock = "LOCK TABLE simulation.presets";
    private const string DeletionLock = "FOR UPDATE";
    private const string UseOfModel = "FOR KEY SHARE";

    private static PostgresServer server = null!;

    private readonly ExperimentTrainer trainer = new();

    public required TestContext TestContext { get; init; }

    private CancellationToken Token => TestContext.CancellationToken;

    [ClassInitialize]
    public static async Task GetServer(TestContext context) =>
        server = await PostgresServer.GetSharedAsync(context.CancellationToken);

    /// <summary>AC-16: 1 completed, 2 failed after a stage, 3 running, 4 waiting, and a training behind them.</summary>
    [TestMethod]
    public async Task StopKeepsWhatHasEndedAndTheNextOneRuns()
    {
        await using var scenario = await trainer.StartHostAsync(server, Token);
        var (id, ids) = await StartFourAsync(scenario, ExperimentTrainer.Create(4, "Mine", stages: 2));
        var next = Read<TrainingStartedDto>(await scenario.PostAsync("/trainings", ExperimentTrainer.CreateTraining("Next"))).Id;
        var before = await ReadRowsAsync(scenario, ids[0], ids[1]);

        await AssertDoneAsync(Stop(scenario, id));

        Assert.AreSequenceEqual(before, await ReadRowsAsync(scenario, ids[0], ids[1]));
        Assert.AreSequenceEqual(
            [$"{ids[0]} 2", $"{ids[1]} 1"],
            await scenario.QueryAsync(
                "SELECT concat_ws(' ', training_id, stage) FROM simulation.trained_models "
                + $"WHERE training_id <> {next} ORDER BY training_id"));
        var experiment = await ExperimentTrainer.GetAsync(scenario, id);
        Assert.AreEqual("1 Completed, 2 Failed", ExperimentTrainer.Describe(experiment));
        Assert.AreEqual(new ExperimentStatusDto("Ended", 4, 2, 2, 1, 2), experiment.Status);
        Assert.AreEqual("Completed", (await PointsTraining.WaitForEndAsync(scenario, next, Token)).State);
        Assert.AreEqual(4, trainer.Opened, "The fourth variant was never given to the trainer.");

        // Nothing is left to stop, and that is no error.
        await AssertDoneAsync(Stop(scenario, id));
        Assert.AreSequenceEqual(before, await ReadRowsAsync(scenario, ids[0], ids[1]));
        await AssertDoneAsync(Delete(scenario, id));
        await AssertNothingLeftAsync(scenario, $"{next}");
    }

    /// <summary>
    /// AC-16: the last save of variant 3 is on its way when the command ends its run, and is done before the command looks again. The
    /// stop keeps the variant, the deletion does not.
    /// </summary>
    [TestMethod]
    [DataRow(false, false)]
    [DataRow(true, false)]
    [DataRow(false, true)]
    [DataRow(true, true)]
    public async Task VariantThatHasEndedByItselfIsKeptByTheStop(bool fails, bool deletes)
    {
        await using var scenario = await trainer.StartHostAsync(server, Token);
        var (id, ids) = await StartFourAsync(scenario, ExperimentTrainer.Create(4));
        trainer.Fails = (_, _) => fails;
        trainer.HoldsEnd = (_, _) => true;
        trainer.Holds = (_, _) => false;
        await trainer.WaitForEndOfStageAsync(3, 1, Token);

        // Weaker than FOR UPDATE: the model and the points refer to this row and are saved before it.
        await using var save = await TestTransaction.BeginAsync(
            scenario.Database, $"SELECT 1 FROM simulation.trainings WHERE id = {ids[2]} FOR NO KEY UPDATE", Token);
        trainer.HoldsEnd = (_, _) => false;
        await scenario.WaitForBlockedAsync("UPDATE simulation.trainings");

        var command = deletes ? Delete(scenario, id) : Stop(scenario, id);
        await WaitUntilGoneAsync(scenario, ids[3]);
        Assert.IsFalse(command.IsCompleted);
        await save.RollbackAsync(Token);

        await AssertDoneAsync(command);
        if (deletes)
        {
            await AssertNothingLeftAsync(scenario);
            return;
        }

        var experiment = await ExperimentTrainer.GetAsync(scenario, id);
        Assert.AreEqual($"1 Completed, 2 Failed, 3 {(fails ? "Failed" : "Completed")}", ExperimentTrainer.Describe(experiment));
        var third = experiment.Variants[2].Training;
        Assert.AreEqual((fails ? "TrainerFailed" : null, !fails), (third.Failure?.Code, third.HasUsableModel));
        Assert.AreEqual(3, trainer.Opened);
    }

    /// <summary>
    /// AC-16: Host goes down when the first step is saved and the second one is not. Afterwards the variant that ran is failed, nothing
    /// of the experiment runs, and the command can be given again.
    /// </summary>
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task HostThatGoesDownBetweenTheStepsLeavesNothingThatRuns(bool deletes)
    {
        await using var scenario = await trainer.StartHostAsync(server, Token);
        var (id, ids) = await StartFourAsync(scenario, ExperimentTrainer.Create(4));
        trainer.IsDeaf = true;
        var command = deletes ? Delete(scenario, id) : Stop(scenario, id);
        await WaitUntilGoneAsync(scenario, ids[3]);

        // The second step waits for the lock of the presets, and Host could not save anything about the third variant. All its
        // connections that wait are cut until it has ended, as with a process that is gone.
        await using (var blocker = await TestTransaction.BeginAsync(
            scenario.Database,
            $"LOCK TABLE simulation.presets IN SHARE ROW EXCLUSIVE MODE; SELECT 1 FROM simulation.trainings WHERE id = {ids[2]} FOR UPDATE",
            Token))
        {
            trainer.Holds = (_, _) => false;
            await scenario.WaitForBlockedAsync(PresetLock);
            await CutAsync();
            var (status, text, code) = await command;
            Assert.AreEqual((HttpStatusCode.ServiceUnavailable, "DatabaseLost"), (status, code), text);
            var stopping = scenario.StopHostAsync();
            while (!stopping.IsCompleted)
            {
                await CutAsync();
                await Task.Delay(50, Token);
            }

            await stopping;
            await blocker.RollbackAsync(Token);
        }

        Assert.AreSequenceEqual(
            ["2"],
            await scenario.QueryAsync($"SELECT state::text FROM simulation.trainings WHERE id = {ids[2]}"),
            "It is still saved as running.");

        trainer.IsDeaf = false;
        await scenario.RestartAsync();

        var left = deletes ? "3 Failed" : "1 Completed, 2 Failed, 3 Failed";
        await ExperimentTrainer.WaitForStatesAsync(scenario, id, left, Token);
        Assert.AreEqual("Interrupted", (await ExperimentTrainer.GetAsync(scenario, id)).Variants[^1].Training.Failure!.Code);
        var next = Read<TrainingStartedDto>(await scenario.PostAsync("/trainings", ExperimentTrainer.CreateTraining("Next"))).Id;
        Assert.AreEqual("Completed", (await PointsTraining.WaitForEndAsync(scenario, next, Token)).State);
        Assert.AreEqual(4, trainer.Opened, "Three variants and the next training.");

        await AssertDoneAsync(deletes ? Delete(scenario, id) : Stop(scenario, id));
        if (deletes)
        {
            await AssertNothingLeftAsync(scenario, $"{next}");
        }
        else
        {
            Assert.AreEqual(left, ExperimentTrainer.Describe(await ExperimentTrainer.GetAsync(scenario, id)));
        }

        Task CutAsync() => scenario.ExecuteAsync(
            "SELECT pg_terminate_backend(pid) FROM pg_stat_activity WHERE datname = current_database() AND wait_event_type = 'Lock'");
    }

    /// <summary>AC-16: the trainer does not notice the end and sends its actions and the model of the stage afterwards.</summary>
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task LateMessageOfTheTrainerSavesNothing(bool deletes)
    {
        await using var scenario = await trainer.StartHostAsync(server, Token);
        var (id, ids) = await StartFourAsync(scenario, ExperimentTrainer.Create(4));
        trainer.IsDeaf = true;
        var command = deletes ? Delete(scenario, id) : Stop(scenario, id);
        await SeriesHost.WaitUntilAsync(() => Task.FromResult((trainer.IsCancelled, "The run was not cancelled.")), Token);

        trainer.Holds = (_, _) => false;
        await AssertDoneAsync(command);

        var next = Read<TrainingStartedDto>(await scenario.PostAsync("/trainings", ExperimentTrainer.CreateTraining("Next"))).Id;
        Assert.AreEqual("Completed", (await PointsTraining.WaitForEndAsync(scenario, next, Token)).State);
        await AssertNothingLeftAsync(scenario, deletes ? $"{next}" : $"{ids[0]},{ids[1]},{next}");
    }

    /// <summary>AC-16: all wait, or the first one runs and nothing has ended. Then the experiment goes too.</summary>
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task StopWithoutAnEndedVariantDeletesTheExperiment(bool isFirstRunning)
    {
        await using var scenario = await trainer.StartHostAsync(server, Token);
        trainer.Holds = (_, _) => true;
        var inFront = "";
        if (!isFirstRunning)
        {
            inFront = $"{Read<TrainingStartedDto>(await scenario.PostAsync("/trainings", ExperimentTrainer.CreateTraining())).Id}";
        }

        var id = (await ExperimentTrainer.StartAsync(scenario, ExperimentTrainer.Create(3))).Id;
        await trainer.WaitForStageAsync(1, 1, Token);

        await AssertDoneAsync(Stop(scenario, id));

        await AssertNothingLeftAsync(scenario, inFront);
        var (status, _, code) = await Stop(scenario, id);
        Assert.AreEqual((HttpStatusCode.NotFound, "ExperimentNotFound"), (status, code));
        Assert.AreEqual(1, trainer.Opened);
    }

    /// <summary>AC-17: in every state, and once more when it has ended. Others stay.</summary>
    [TestMethod]
    public async Task DeleteRemovesEverythingInEveryState()
    {
        await using var scenario = await trainer.StartHostAsync(server, Token);
        var other = (await ExperimentTrainer.StartAsync(scenario, ExperimentTrainer.Create(2, stages: 2)));
        await ExperimentTrainer.WaitForStatesAsync(scenario, other.Id, "1 Completed, 2 Completed", Token);
        var others = other.Variants.Select(item => item.Training.Id).ToArray();
        var before = await ReadRowsAsync(scenario, others);
        Assert.Contains("points", before[0]);

        // Runs 3 to 6 are the variants.
        trainer.Fails = (run, stage) => (run, stage) == (4, 2);
        trainer.Holds = (run, stage) => (run, stage) == (5, 2);
        var id = (await ExperimentTrainer.StartAsync(scenario, ExperimentTrainer.Create(4, stages: 2))).Id;
        await trainer.WaitForStageAsync(5, 2, Token);
        Assert.AreEqual(
            "1 Completed, 2 Failed, 3 Running, 4 Queued", ExperimentTrainer.Describe(await ExperimentTrainer.GetAsync(scenario, id)));

        await AssertDoneAsync(Delete(scenario, id));

        await AssertNothingLeftAsync(scenario, string.Join(",", others), experiments: 1);
        Assert.AreSequenceEqual(before, await ReadRowsAsync(scenario, others));
        Assert.AreEqual(5, trainer.Opened);

        await AssertDoneAsync(Delete(scenario, other.Id));
        await AssertNothingLeftAsync(scenario);
    }

    /// <summary>
    /// AC-17: models of both sides of two ended variants are used by everything that can use one while the third one runs. All users
    /// are named, nothing is gone, and the run goes on to its next saved stage. A stop of the same experiment is possible.
    /// </summary>
    [TestMethod]
    public async Task ModelsInUseRefuseTheWholeDeletion()
    {
        await using var scenario = await trainer.StartHostAsync(server, Token);
        scenario.Brain.Know(5 ^ 0x547261696E696E67, 40_000);
        trainer.Holds = (run, _) => run == 3;
        var experiment = await ExperimentTrainer.StartAsync(scenario, ExperimentTrainer.CreateJoint(4, stages: 2) with { Name = "Both" });
        await trainer.WaitForStageAsync(3, 1, Token);
        var ids = experiment.Variants.Select(item => item.Training.Id).ToArray();

        Read<PresetDto>(await scenario.PostAsync(
            "/presets", new SavePresetDto { Name = "p", Brain = TrainedModel, ModelId = ids[0], Enemies = new() { Count = 1 } }));
        Read<PresetDto>(await scenario.PostAsync(
            "/presets", new SavePresetDto { Name = "q", Enemies = new() { Count = 1, Brain = TrainedModel, ModelId = ids[1] } }));
        var against = Read<TrainingStartedDto>(await scenario.PostAsync("/trainings", ExperimentTrainer.CreateTraining("Against") with
        {
            Enemies = new EnemySettingsDto { Count = 1, Brain = TrainedModel, ModelId = ids[0] },
        })).Id;

        // 1 waits, 3 is stopped, 4 interrupted, and 5 has ended, which is no use.
        var series = new List<long>();
        foreach (var (state, model, ofHero) in new[] { (1, ids[0], false), (3, ids[1], true), (4, ids[1], false), (5, ids[0], true) })
        {
            series.Add(await SavedRows.InsertSeriesAsync(scenario, [], state, left: 1));
            await scenario.ExecuteAsync(
                $"UPDATE simulation.series SET {(ofHero ? "actor_brain = 3, model_id" : "enemy_brain = 3, map_enemy_count = 1, enemy_value = 1, enemy_model_id")} = {model} "
                + $"WHERE id = {series[^1]}");
        }

        var before = await ReadRowsAsync(scenario, ids);

        var (status, text, code) = await Delete(scenario, experiment.Id);

        Assert.AreEqual((HttpStatusCode.Conflict, "ExperimentInUse"), (status, code), text);
        var users = JsonElement.Parse(text).GetProperty("variants").Deserialize<VariantInUseDto[]>(JsonSerializerOptions.Web)!;
        Assert.AreSequenceEqual(
            [
                $"{ids[0]} 1 Both v1: {series[0]} / p / Against",
                $"{ids[1]} 2 Both v2: {series[1]},{series[2]} / q / ",
            ],
            users.Select(user => $"{user.TrainingId} {user.Variant} {user.Name}: {string.Join(',', user.SeriesIds)} / "
                + $"{string.Join(',', user.PresetNames)} / {string.Join(',', user.TrainingNames)}"));
        Assert.AreSequenceEqual(before, await ReadRowsAsync(scenario, ids));
        Assert.IsFalse(trainer.IsCancelled);

        // The run goes on: its first stage ends and is saved, and the second one begins.
        trainer.Holds = (run, stage) => run == 3 && stage == 2;
        await trainer.WaitForStageAsync(3, 2, Token);
        var third = (await ExperimentTrainer.GetAsync(scenario, experiment.Id)).Variants[2].Training;
        Assert.AreEqual(("Running", "Finished", "Running"), (third.State, third.Stages[0].State, third.Stages[1].State));
        Assert.AreSequenceEqual(
            ["1", "2"],
            await scenario.QueryAsync($"SELECT side::text FROM simulation.trained_models WHERE training_id = {ids[2]} ORDER BY side"));

        await AssertDoneAsync(Stop(scenario, experiment.Id));
        Assert.AreEqual(
            "1 Completed, 2 Completed", ExperimentTrainer.Describe(await ExperimentTrainer.GetAsync(scenario, experiment.Id)));
        Assert.AreNotEqual(0, against);
    }

    /// <summary>AC-17: a preset with the model of variant 1 is saved at the same moment. Both are transactions of Host.</summary>
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task OfAPresetAndADeletionAtTheSameMomentOneSucceeds(bool isPresetFirst)
    {
        await using var scenario = await trainer.StartHostAsync(server, Token);
        var (id, ids) = await StartFourAsync(scenario, ExperimentTrainer.Create(4, stages: 2), heldStage: 1);
        var preset = new SavePresetDto { Name = "p", Brain = TrainedModel, ModelId = ids[0] };

        // Both need this row after they have the lock of the presets, so the first one waits there and the second one for the presets.
        await using var blocker = await TestTransaction.BeginAsync(
            scenario.Database, $"SELECT 1 FROM simulation.trainings WHERE id = {ids[0]} FOR UPDATE", Token);
        Task<(HttpStatusCode Status, string Text, string? Code)> saving, deleting;
        if (isPresetFirst)
        {
            saving = scenario.PostAsync("/presets", preset);
            await scenario.WaitForBlockedAsync(UseOfModel);
            deleting = Delete(scenario, id);
        }
        else
        {
            deleting = Delete(scenario, id);
            await scenario.WaitForBlockedAsync(DeletionLock);
            saving = scenario.PostAsync("/presets", preset);
        }

        await scenario.WaitForBlockedAsync(PresetLock);
        await blocker.RollbackAsync(Token);

        var (saved, deleted) = (await saving, await deleting);
        if (!isPresetFirst)
        {
            Assert.AreEqual(HttpStatusCode.NoContent, deleted.Status, deleted.Text);
            Assert.AreEqual(HttpStatusCode.BadRequest, saved.Status, saved.Text);
            Assert.IsTrue(JsonElement.Parse(saved.Text).GetProperty("errors").TryGetProperty("modelId", out _), saved.Text);
            await AssertNothingLeftAsync(scenario);
            return;
        }

        Read<PresetDto>(saved);
        Assert.AreEqual((HttpStatusCode.Conflict, "ExperimentInUse"), (deleted.Status, deleted.Code), deleted.Text);
        trainer.Holds = (_, _) => false;
        await ExperimentTrainer.WaitForStatesAsync(scenario, id, "1 Completed, 2 Failed, 3 Completed, 4 Completed", Token);
        Assert.AreEqual(4, trainer.Opened);
    }

    /// <summary>
    /// A save of an earlier command that Host has given up is committed while the next command waits for it: an earlier deletion of the
    /// experiment, or of its last but one training.
    /// </summary>
    [TestMethod]
    public async Task DeletionThatIsCommittedLateIsSeenByTheNextCommand()
    {
        await using var scenario = await trainer.StartHostAsync(server, Token);
        var commands = new Func<long, long, Task<(HttpStatusCode Status, string Text, string? Code)>>[]
        {
            (id, _) => Delete(scenario, id),
            (id, _) => Stop(scenario, id),
            (_, training) => ExperimentTrainer.SendAsync(scenario, HttpMethod.Delete, $"/trainings/{training}", Token),
        };
        foreach (var command in commands)
        {
            var (id, ids) = await StartEndedAsync(scenario);
            await using var earlier = await TestTransaction.BeginAsync(
                scenario.Database,
                "LOCK TABLE simulation.presets IN SHARE ROW EXCLUSIVE MODE; "
                + $"DELETE FROM simulation.trainings WHERE experiment_id = {id}; DELETE FROM simulation.experiments WHERE id = {id}",
                Token);
            var next = command(id, ids[1]);
            await scenario.WaitForBlockedAsync(PresetLock);
            await earlier.CommitAsync(Token);
            Assert.AreEqual(HttpStatusCode.NotFound, (await next).Status);
            await AssertNothingLeftAsync(scenario);

            (id, ids) = await StartEndedAsync(scenario);
            await using var ofFirst = await TestTransaction.BeginAsync(
                scenario.Database,
                $"SELECT 1 FROM simulation.experiments WHERE id = {id} FOR UPDATE; DELETE FROM simulation.trainings WHERE id = {ids[0]}",
                Token);
            next = command(id, ids[1]);
            await scenario.WaitForBlockedAsync("simulation.experiments");
            await ofFirst.CommitAsync(Token);
            await AssertDoneAsync(next);
            if (command == commands[1])
            {
                await AssertNothingLeftAsync(scenario, $"{ids[1]}", experiments: 1);
                await AssertDoneAsync(Delete(scenario, id));
            }

            await AssertNothingLeftAsync(scenario);
        }
    }

    /// <summary>
    /// An earlier deletion that was given up is committed between the two steps of the next command. Nothing is left to do then, and the
    /// queue goes on.
    /// </summary>
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task ExperimentThatIsGoneBeforeTheSecondStepIsDone(bool deletes)
    {
        await using var scenario = await trainer.StartHostAsync(server, Token);
        var (id, ids) = await StartFourAsync(scenario, ExperimentTrainer.Create(4));
        trainer.IsDeaf = true;
        var command = deletes ? Delete(scenario, id) : Stop(scenario, id);
        await WaitUntilGoneAsync(scenario, ids[3]);
        await scenario.ExecuteAsync(
            $"DELETE FROM simulation.trainings WHERE experiment_id = {id}; DELETE FROM simulation.experiments WHERE id = {id}");
        trainer.Holds = (_, _) => false;

        await AssertDoneAsync(command);

        var next = Read<TrainingStartedDto>(await scenario.PostAsync("/trainings", ExperimentTrainer.CreateTraining("Next"))).Id;
        Assert.AreEqual("Completed", (await PointsTraining.WaitForEndAsync(scenario, next, Token)).State);
        await AssertNothingLeftAsync(scenario, $"{next}");
    }

    /// <summary>AC-17: of a start with the model of a variant and the deletion exactly one succeeds.</summary>
    [TestMethod]
    [DataRow("/series")]
    [DataRow("/trainings")]
    [DataRow("/presets")]
    public async Task OfAStartAndADeletionAtTheSameTimeOneSucceeds(string path)
    {
        const int rounds = 12;
        await using var scenario = await trainer.StartHostAsync(server, Token);
        scenario.Brain.Know(5 ^ 0x547261696E696E67, 40_000);
        scenario.Brain.Know(7, 1);
        var (starts, run) = (0, 0);
        for (var round = 0; round < rounds; round++)
        {
            // Variant 1 has ended, 2 runs and 3 waits.
            var held = run + 2;
            trainer.Holds = (number, _) => number >= held;
            var experiment = await ExperimentTrainer.StartAsync(scenario, ExperimentTrainer.CreateJoint(3));
            await trainer.WaitForStageAsync(held, 1, Token);
            var model = experiment.Variants[0].Training.Id;
            object use = path switch
            {
                "/series" => new StartSeriesDto { Episodes = 1, Seed = 7, MaxTurns = 1, Brain = TrainedModel, ModelId = model, Enemies = new() { Count = 1, Brain = TrainedModel, ModelId = model } },
                "/trainings" => ExperimentTrainer.CreateTraining($"x {round}") with { Enemies = new() { Count = 1, Brain = TrainedModel, ModelId = model } },
                _ => new SavePresetDto { Name = $"x {round}", Brain = TrainedModel, ModelId = model },
            };

            async Task<HttpStatusCode> WaitAndSendAsync(int turn, Func<Task<(HttpStatusCode Status, string Text, string? Code)>> send)
            {
                await Task.Delay(round % 4 == turn ? 4 : 0, Token);
                return (await send()).Status;
            }

            var start = WaitAndSendAsync(1, () => scenario.PostAsync(path, use));
            var deletion = WaitAndSendAsync(3, () => Delete(scenario, experiment.Id));
            var answers = (await start, await deletion);
            var isStarted = answers == (HttpStatusCode.Created, HttpStatusCode.Conflict);
            Assert.IsTrue(isStarted || answers == (HttpStatusCode.BadRequest, HttpStatusCode.NoContent), $"Round {round}: {answers}");
            starts += isStarted ? 1 : 0;
            Assert.AreSequenceEqual(
                [isStarted ? "3" : "0"],
                await scenario.QueryAsync($"SELECT count(*)::text FROM simulation.trainings WHERE experiment_id = {experiment.Id}"));
            trainer.Holds = (_, _) => false;
            await SeriesHost.WaitUntilAsync(
                async () => ((await scenario.QueryAsync("""
                    SELECT ((SELECT count(*) FROM simulation.series WHERE state IN (1, 2))
                        + (SELECT count(*) FROM simulation.trainings WHERE state IN (1, 2)))::text
                    """)).Single() == "0", "The queue does not become empty."),
                Token);
            run = trainer.Opened;
        }

        TestContext.WriteLine($"{starts} of {rounds} starts were first");
    }

    /// <summary>AC-18: the last two trainings are deleted at the same time, or one of them and the experiment.</summary>
    [TestMethod]
    public async Task ExperimentGoesWithItsLastTrainingsAtTheSameTime()
    {
        await using var scenario = await trainer.StartHostAsync(server, Token);
        for (var round = 0; round < 16; round++)
        {
            // In every other round one of them runs and the other one waits.
            trainer.Holds = (_, _) => round % 2 == 1;
            var experiment = await ExperimentTrainer.StartAsync(scenario, ExperimentTrainer.Create(2));
            if (round % 2 == 0)
            {
                await ExperimentTrainer.WaitForStatesAsync(scenario, experiment.Id, "1 Completed, 2 Completed", Token);
            }

            var answers = await Task.WhenAll(
                ExperimentTrainer.SendAsync(scenario, HttpMethod.Delete, $"/trainings/{experiment.Variants[0].Training.Id}", Token),
                round % 4 > 1
                    ? Delete(scenario, experiment.Id)
                    : ExperimentTrainer.SendAsync(scenario, HttpMethod.Delete, $"/trainings/{experiment.Variants[1].Training.Id}", Token));
            Assert.IsTrue(
                answers[1].Status == HttpStatusCode.NoContent
                && (answers[0].Status == HttpStatusCode.NoContent || (round % 4 > 1 && answers[0].Status == HttpStatusCode.NotFound)),
                $"Round {round}: {answers[0]} {answers[1]}");
            await AssertNothingLeftAsync(scenario);
        }
    }

    /// <summary>AC-18, and the deletion of several rows of Trainings (spec 0021): one request for each, the newest first.</summary>
    [TestMethod]
    public async Task DeletedTrainingsAreAGapAndTheLastOneTakesTheExperiment()
    {
        await using var scenario = await trainer.StartHostAsync(server, Token);
        var single = Read<TrainingStartedDto>(await scenario.PostAsync("/trainings", ExperimentTrainer.CreateTraining("Single"))).Id;
        var (id, ids) = await StartEndedAsync(scenario, variants: 3);
        var (other, others) = await StartEndedAsync(scenario, variants: 2);

        await DeleteTrainingAsync(ids[1]);
        var experiment = await ExperimentTrainer.GetAsync(scenario, id);
        Assert.AreEqual("1 Completed, 3 Completed", ExperimentTrainer.Describe(experiment));
        Assert.AreEqual(new ExperimentStatusDto("Ended", 3, 2, 2, 0, 1), experiment.Status);

        foreach (var training in new[] { others[1], ids[2], single })
        {
            await DeleteTrainingAsync(training);
        }

        Assert.AreEqual("1 Completed", ExperimentTrainer.Describe(await ExperimentTrainer.GetAsync(scenario, id)));
        Assert.AreEqual("1 Completed", ExperimentTrainer.Describe(await ExperimentTrainer.GetAsync(scenario, other)));
        await DeleteTrainingAsync(ids[0]);
        var (status, _, code) = await ExperimentTrainer.SendAsync(scenario, HttpMethod.Get, $"/experiments/{id}", Token);
        Assert.AreEqual((HttpStatusCode.NotFound, "ExperimentNotFound"), (status, code));
        await AssertNothingLeftAsync(scenario, $"{others[0]}", experiments: 1);

        async Task DeleteTrainingAsync(long training) =>
            await AssertDoneAsync(ExperimentTrainer.SendAsync(scenario, HttpMethod.Delete, $"/trainings/{training}", Token));
    }

    /// <summary>
    /// AC-18: two ended series with the models of two variants and an ended training against one of them keep the last names, and the
    /// live run with such a model cannot be saved.
    /// </summary>
    [TestMethod]
    public async Task OthersKeepTheLastNamesOfDeletedVariants()
    {
        await using var scenario = await trainer.StartHostAsync(server, Token);
        scenario.Brain.Know(5 ^ 0x547261696E696E67, 40_000);
        scenario.Brain.Know(8, 2);
        var experiment = await ExperimentTrainer.StartAsync(scenario, ExperimentTrainer.CreateJoint(3) with { Name = "Both" });
        await ExperimentTrainer.WaitForStatesAsync(scenario, experiment.Id, "1 Completed, 2 Completed, 3 Completed", Token);
        var ids = experiment.Variants.Select(item => item.Training.Id).ToArray();
        var ofHero = await scenario.RunSeriesAsync(new StartSeriesDto
        {
            Episodes = 2, Seed = 8, MaxTurns = 1, Brain = TrainedModel, ModelId = ids[0], Enemies = new() { Count = 1 },
        });
        var ofEnemies = await scenario.RunSeriesAsync(new StartSeriesDto
        {
            Episodes = 2, Seed = 8, MaxTurns = 1, Enemies = new() { Count = 1, Brain = TrainedModel, ModelId = ids[1] },
        });
        var against = Read<TrainingStartedDto>(await scenario.PostAsync("/trainings", ExperimentTrainer.CreateTraining("Against") with
        {
            Enemies = new EnemySettingsDto { Count = 1, Brain = TrainedModel, ModelId = ids[0] },
        })).Id;
        Assert.AreEqual("Completed", (await PointsTraining.WaitForEndAsync(scenario, against, Token)).State);
        using (var renamed = await scenario.Host.Client.PutAsJsonAsync(
            $"/api/trainings/{ids[0]}/name", new RenameTrainingDto { Name = "Renamed" }, Token))
        {
            Assert.IsTrue(renamed.IsSuccessStatusCode);
        }

        scenario.Brain.Know(9, 1);
        var (status, text, _) = await scenario.PostAsync(
            "/live-runs", new StartLiveRunDto { Seed = 9, MaxTurns = 1, Brain = TrainedModel, ModelId = ids[0] });
        Assert.AreEqual(HttpStatusCode.Created, status, text);
        var liveRun = JsonElement.Parse(text).GetProperty("id").GetString();
        await SeriesHost.WaitUntilAsync(
            async () => ((await scenario.ReadAsync<LiveRunDto>($"/live-runs/{liveRun}")).State != "Running", "The live run does not end."),
            Token);

        Assert.IsNull((await scenario.ReadAsync<LiveRunDto>($"/live-runs/{liveRun}")).Failure);

        await AssertDoneAsync(Delete(scenario, experiment.Id));

        ofHero = await scenario.GetAsync(ofHero.Id);
        Assert.AreEqual((ids[0], "Renamed", true), (ofHero.ModelId, ofHero.ModelName, ofHero.ModelDeleted));
        ofEnemies = await scenario.GetAsync(ofEnemies.Id);
        Assert.AreEqual(
            (ids[1], "Both v2", true), (ofEnemies.Enemies.ModelId, ofEnemies.Enemies.ModelName, ofEnemies.Enemies.ModelDeleted));
        var training = await scenario.ReadAsync<TrainingDto>($"/trainings/{against}");
        Assert.AreEqual((ids[0], "Renamed", true), (training.Enemies.ModelId, training.Enemies.ModelName, training.Enemies.ModelDeleted));
        var saved = await scenario.PostAsync($"/live-runs/{liveRun}/save");
        Assert.AreEqual((HttpStatusCode.Conflict, "ModelDeleted"), (saved.Status, saved.Code));
        await AssertNothingLeftAsync(scenario, $"{against}");
    }

    private static T Read<T>((HttpStatusCode Status, string Text, string? Code) answer) => ExperimentTrainer.Read<T>(answer);

    private Task<(HttpStatusCode Status, string Text, string? Code)> Stop(SeriesScenario scenario, long id) =>
        ExperimentTrainer.SendAsync(scenario, HttpMethod.Post, $"/experiments/{id}/stop", Token);

    private Task<(HttpStatusCode Status, string Text, string? Code)> Delete(SeriesScenario scenario, long id) =>
        ExperimentTrainer.SendAsync(scenario, HttpMethod.Delete, $"/experiments/{id}", Token);

    private static async Task AssertDoneAsync(Task<(HttpStatusCode Status, string Text, string? Code)> command)
    {
        var (status, text, _) = await command;
        Assert.AreEqual(HttpStatusCode.NoContent, status, text);
    }

    /// <summary>1 is completed, 2 has failed in its last stage, 3 waits in its last one, or in the given one, and 4 waits for it.</summary>
    private async Task<(long Id, long[] Trainings)> StartFourAsync(
        SeriesScenario scenario, StartExperimentDto start, int? heldStage = null)
    {
        var last = start.Training!.Stages!.Count;
        trainer.Fails = (run, stage) => run == 2 && stage == last;
        trainer.Holds = (run, stage) => run == 3 && stage >= (heldStage ?? last);
        var experiment = await ExperimentTrainer.StartAsync(scenario, start);
        await trainer.WaitForStageAsync(3, heldStage ?? last, Token);
        await ExperimentTrainer.WaitForStatesAsync(scenario, experiment.Id, "1 Completed, 2 Failed, 3 Running, 4 Queued", Token);
        return (experiment.Id, [.. experiment.Variants.Select(item => item.Training.Id)]);
    }

    private async Task<(long Id, long[] Trainings)> StartEndedAsync(SeriesScenario scenario, int variants = 2)
    {
        var experiment = await ExperimentTrainer.StartAsync(scenario, ExperimentTrainer.Create(variants));
        await ExperimentTrainer.WaitForStatesAsync(
            scenario, experiment.Id, string.Join(", ", Enumerable.Range(1, variants).Select(number => $"{number} Completed")), Token);
        return (experiment.Id, [.. experiment.Variants.Select(item => item.Training.Id)]);
    }

    private Task WaitUntilGoneAsync(SeriesScenario scenario, long training) => SeriesHost.WaitUntilAsync(
        async () => ((await scenario.QueryAsync($"SELECT id::text FROM simulation.trainings WHERE id = {training}")).Length == 0,
            $"Training {training} is still there."),
        Token);

    /// <summary>Everything that is saved of these trainings.</summary>
    private static Task<string[]> ReadRowsAsync(SeriesScenario scenario, params long[] ids) => scenario.QueryAsync(
        $"""
        SELECT jsonb_build_object(
            'training', to_jsonb(training),
            'stages', (SELECT jsonb_agg(to_jsonb(stage) ORDER BY number) FROM simulation.training_stages AS stage WHERE training_id = id),
            'points', (SELECT jsonb_agg(to_jsonb(point) ORDER BY number) FROM simulation.training_points AS point WHERE training_id = id),
            'models', (SELECT jsonb_agg(to_jsonb(model) ORDER BY side) FROM simulation.trained_models AS model WHERE training_id = id))::text
        FROM simulation.trainings AS training WHERE id IN ({string.Join(",", ids)}) ORDER BY id
        """);

    /// <param name="trainings">The ids of those that must still be there. All have their stages.</param>
    private static async Task AssertNothingLeftAsync(SeriesScenario scenario, string trainings = "", int? experiments = null)
    {
        foreach (var (table, column) in new[] { ("trainings", "id"), ("training_stages", "training_id") })
        {
            Assert.AreSequenceEqual(
                [trainings],
                await scenario.QueryAsync(
                    $"SELECT coalesce(string_agg(id::text, ',' ORDER BY id), '') FROM (SELECT DISTINCT {column} AS id FROM simulation.{table}) AS ids"),
                table);
        }

        foreach (var table in new[] { "training_points", "trained_models" })
        {
            Assert.AreSequenceEqual(
                ["0"],
                await scenario.QueryAsync($"SELECT count(*)::text FROM simulation.{table} WHERE training_id <> ALL ('{{{trainings}}}'::bigint[])"),
                table);
        }

        var left = await scenario.QueryAsync("SELECT count(*)::text FROM simulation.experiments");
        var used = await scenario.QueryAsync("SELECT count(DISTINCT experiment_id)::text FROM simulation.trainings");
        Assert.AreSequenceEqual(used, left);
        if (experiments is { } count)
        {
            Assert.AreSequenceEqual([$"{count}"], left);
        }
    }
}
