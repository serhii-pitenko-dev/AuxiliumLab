using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using AiSandBox.Api.Dtos;
using Aisandbox.Training.V1;
using Serilog.Events;

namespace AiSandBox.IntegrationTests;

/// <summary>
/// Spec 0019, AC-5 and AC-6: which points of a training are in the real database after every kind of end. Everybody only stays, so
/// all episodes are alike and the points of a stage are written here by hand.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class TrainingPointsStorageTests
{
    /// <summary>
    /// Two enemies and the hero, 20 turns: an episode has 60 messages, and 8 end together. The stages need 100 episodes, so each
    /// ends after 780 messages with 104. Learnings after 190, 380 and 600 messages: 24, 48 and 80 episodes have ended then. A
    /// point needs 1 episode. Whoever only stays gets the whole penalty: -0.5 for the hero, -0.25 for each enemy.
    /// </summary>
    private static readonly string[] JointPoints =
    [
        "1/1: 24 480, 24 0 0 24 480, Hero -12 24 0 -, Enemy -6 24 - -",
        "2/1: 48 960, 24 0 0 24 480, Hero -12 24 - -, Enemy -6 24 - -3",
        "3/1: 80 1600, 32 0 0 32 640, Hero -16 32 0.5 0, Enemy -8 32 1 -",
        "4/1: 104 2080, 24 0 0 24 480, Hero -12 24 - -, Enemy -6 24 - -",
    ];

    /// <summary>
    /// Without enemies: 64 turns are 64 messages, and a rollout has 2,048, so 256 episodes. The stages need 1,000, so 4 rollouts.
    /// The trainer learns after each.
    /// </summary>
    private static readonly string[] HeroPoints =
    [
        "1/1: 256 16384, 256 0 0 256 16384, Hero -128 256 0 -",
        "2/1: 512 32768, 256 0 0 256 16384, Hero -128 256 - -3",
        "3/1: 768 49152, 256 0 0 256 16384, Hero -128 256 0.5 0",
        "4/1: 1024 65536, 256 0 0 256 16384, Hero -128 256 1 -",
    ];

    private static readonly byte[] JointModel = ReadModel("model-v2-r3.onnx");
    private static readonly byte[] HeroModel = ReadModel("model-r3.onnx");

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

    /// <summary>
    /// The second and the last save with points of the first stage. In a training with enemies a save has the point that was just
    /// made, without enemies the one before; the last point of a stage goes with its result and model.
    /// </summary>
    [TestMethod]
    [DataRow(true, BreakAt.Start, 2, 1)]
    [DataRow(true, BreakAt.Insert, 2, 1)]
    [DataRow(true, BreakAt.Commit, 2, 1)]
    [DataRow(true, BreakAt.Answer, 2, 2)]
    [DataRow(true, BreakAt.Start, 4, 3)]
    [DataRow(true, BreakAt.Insert, 4, 3)]
    [DataRow(true, BreakAt.Commit, 4, 3)]
    [DataRow(true, BreakAt.Answer, 4, 4)]
    [DataRow(false, BreakAt.Start, 2, 1)]
    [DataRow(false, BreakAt.Insert, 2, 1)]
    [DataRow(false, BreakAt.Commit, 2, 1)]
    [DataRow(false, BreakAt.Answer, 2, 2)]
    [DataRow(false, BreakAt.Start, 4, 3)]
    [DataRow(false, BreakAt.Commit, 4, 3)]
    [DataRow(false, BreakAt.Answer, 4, 4)]
    public async Task LostDatabaseLosesAtMostTheLastPoint(bool isJoint, BreakAt place, int save, int saved)
    {
        var database = await server.CreateMigratedDatabaseAsync(Token);
        await using var proxy = new DatabaseProxy(database, place, save);

        // Before the save: with enemies when the learning is reported, otherwise when the rollout after it is full.
        var last = isJoint ? (save == 2 ? 380 : 780) : save == 2 ? (3 * 2048) - 1 : 4 * 2048;
        await using var trainer = await StartTrainerAsync(isJoint, message =>
        {
            if (place == BreakAt.Start && message == (1, last) && !proxy.Broken.IsCompleted)
            {
                proxy.Break();
            }

            return null;
        });
        await using var scenario = SeriesScenario.StartWithoutWaiting(
            proxy.ConnectionString, Token, new() { ["Trainer:Address"] = trainer.Address });
        await scenario.Host.WaitUntilReadyAsync(Token);
        var id = await StartTrainingAsync(scenario, isJoint, stages: 2);
        await proxy.Broken.WaitAsync(TimeSpan.FromSeconds(60), Token);
        await WaitForWarningAsync("database");
        proxy.Repair();
        await WaitForWarningAsync("The database is back");

        var training = await scenario.ReadAsync<TrainingDto>($"/trainings/{id}");
        Assert.AreEqual(("Failed", "Interrupted"), (training.State, training.Failure?.Code));
        Assert.AreSequenceEqual(GetRecord(isJoint).Take(saved), await ReadPointsAsync(scenario, id));

        // The result, the model and the last point of a stage are there together or not at all.
        Assert.AreEqual(saved == 4, training.Stages[0].State is not "Running", training.Stages[0].State);
        Assert.AreEqual(saved == 4, training.HasUsableModel);
        Assert.AreEqual(saved, (await scenario.ReadAsync<PagedListDto<TrainingSummaryDto>>("/trainings")).Items.Single().Points);

        // The next one is not affected, and begins with the number 1.
        id = await StartTrainingAsync(scenario, isJoint, stages: 1);
        await WaitForEndAsync(scenario, id);
        Assert.AreSequenceEqual(GetRecord(isJoint), await ReadPointsAsync(scenario, id));

        Task WaitForWarningAsync(string text) => SeriesHost.WaitUntilAsync(
            () => Task.FromResult((
                scenario.Events.Any(entry => entry.Level >= LogEventLevel.Warning
                    && entry.RenderMessage(CultureInfo.InvariantCulture).Contains(text, StringComparison.OrdinalIgnoreCase)),
                $"Not in the log: {text}")),
            Token);
    }

    /// <summary>The insert of the last point of the stage is refused, then nothing of the stage's end is saved.</summary>
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task StageIsNotFinishedWithoutItsLastPoint(bool isJoint)
    {
        await using var trainer = await StartTrainerAsync(isJoint);
        await using var scenario = await StartAsync(trainer);
        await scenario.ExecuteAsync(
            """
            CREATE FUNCTION public.refuse_point() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN RAISE EXCEPTION 'planned'; END $$;
            CREATE TRIGGER refuse_point BEFORE INSERT ON simulation.training_points
                FOR EACH ROW WHEN (NEW.number = 4) EXECUTE FUNCTION public.refuse_point()
            """);
        var id = await StartTrainingAsync(scenario, isJoint, stages: 1);

        var training = await WaitForEndAsync(scenario, id);

        Assert.AreEqual(("Failed", "Running", false), (training.State, training.Stages[0].State, training.HasUsableModel));
        Assert.AreSequenceEqual(["0"], await scenario.QueryAsync("SELECT count(*)::text FROM simulation.trained_models"));
        Assert.AreSequenceEqual(GetRecord(isJoint).Take(3), await ReadPointsAsync(scenario, id));
    }

    /// <summary>
    /// Ends in the first stage after the second learning, when more episodes have ended, and with a damaged model at the end of the
    /// stage. Without enemies the second point waits for the next save: a failure saves it, the end of Host does not.
    /// </summary>
    [TestMethod]
    [DataRow(true, "host", 2)]
    [DataRow(true, "trainer", 2)]
    [DataRow(true, "broken", 2)]
    [DataRow(true, "model", 4)]
    [DataRow(false, "host", 1)]
    [DataRow(false, "trainer", 2)]
    [DataRow(false, "broken", 2)]
    [DataRow(false, "model", 4)]
    public async Task EndBeforeTheResultKeepsThePoints(bool isJoint, string end, int saved)
    {
        var isHeld = new TaskCompletionSource();
        var place = end == "model" ? (isJoint ? 780 : 4 * 2048) : isJoint ? 500 : 5000;
        await using var trainer = await StartTrainerAsync(isJoint, message => message != (1, place) ? null : async call =>
        {
            switch (end)
            {
                case "host":
                    isHeld.SetResult();
                    await call.StaySilentAsync();
                    break;
                case "trainer":
                    await call.SendFailureAsync("planned");
                    break;
                case "broken":
                    await call.BreakConnectionAsync();
                    break;
                default:
                    call.GetModel = null;
                    await call.SendModelAsync([1, 2, 3]);
                    await call.ReadAsync();
                    break;
            }
        });
        await using var scenario = await StartAsync(trainer);
        var id = await StartTrainingAsync(scenario, isJoint, stages: 1);
        if (end == "host")
        {
            await isHeld.Task.WaitAsync(TimeSpan.FromSeconds(60), Token);
            await scenario.RestartAsync();
        }

        var training = await WaitForEndAsync(scenario, id);

        Assert.AreEqual(("Failed", end == "host" ? "Interrupted" : "TrainerFailed"), (training.State, training.Failure!.Code));
        Assert.AreEqual(("Running", false), (training.Stages[0].State, training.HasUsableModel));
        Assert.AreSequenceEqual(GetRecord(isJoint).Take(saved), await ReadPointsAsync(scenario, id));

        // What was read stays the same after another start.
        await scenario.RestartAsync();
        Assert.AreSequenceEqual(GetRecord(isJoint).Take(saved), await ReadPointsAsync(scenario, id));
    }

    /// <summary>
    /// AC-5: values as they are in the answer, from gRPC through the database. The last point is in the transaction of the model.
    /// </summary>
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task MissingValuesAnd0AreNotTheSameInTheAnswer(bool isJoint)
    {
        await using var trainer = await StartTrainerAsync(isJoint);
        await using var scenario = await StartAsync(trainer);
        var id = await StartTrainingAsync(scenario, isJoint, stages: 1);
        Assert.AreEqual("Completed", (await WaitForEndAsync(scenario, id)).State);

        using var response = await scenario.Host.Client.GetAsync($"/api/trainings/{id}/points", Token);
        var text = await response.Content.ReadAsStringAsync(Token);
        Assert.AreSequenceEqual(
            isJoint
                ? [
                    "0,null", "null,null",
                    "null,null", "null,-3",
                    "0.5,0", "1,null",
                    "null,null", "null,null",
                ]
                : ["0,null", "null,-3", "0.5,0", "1,null"],
            Regex.Matches(text, "\"randomness\":([^,]+),\"prediction\":([^}]+)}").Select(match => $"{match.Groups[1]},{match.Groups[2]}"));
        Assert.AreSequenceEqual(GetRecord(isJoint), await ReadPointsAsync(scenario, id));
        Assert.AreSequenceEqual(GetRecord(isJoint).Skip(3), await ReadPointsAsync(scenario, id, after: 3));
        Assert.IsEmpty(await ReadPointsAsync(scenario, id, after: 4));
        Assert.AreEqual(HttpStatusCode.NotFound, await GetStatusAsync($"{id + 1}/points"));
        Assert.AreEqual(HttpStatusCode.BadRequest, await GetStatusAsync($"{id}/points?after=-1"));
        Assert.AreSequenceEqual(
            ["1"],
            await scenario.QueryAsync(
                """
                SELECT count(DISTINCT xmin::text)::text FROM (
                    SELECT xmin FROM simulation.training_points WHERE number = 4
                    UNION ALL SELECT xmin FROM simulation.trained_models
                    UNION ALL SELECT xmin FROM simulation.training_stages) AS item
                """));

        // The columns of a side that does not learn are empty.
        Assert.AreSequenceEqual(
            [isJoint ? "4" : "0"], await scenario.QueryAsync("SELECT count(enemy_reward_episodes)::text FROM simulation.training_points"));

        async Task<HttpStatusCode> GetStatusAsync(string path)
        {
            using var answer = await scenario.Host.Client.GetAsync($"/api/trainings/{path}", Token);
            return answer.StatusCode;
        }
    }

    /// <summary>The save with the second point waits for the test when the user cancels. An ended training is deleted with its points.</summary>
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task CancelDuringASaveLeavesNoPointAndTouchesNoOther(bool isJoint)
    {
        TestTransaction? held = null;
        var database = "";
        var trainings = 0;
        await using var trainer = await StartTrainerAsync(isJoint, message =>
        {
            trainings += message == (1, 1) ? 1 : 0;

            // The save comes with a later message, so the lock is there before it.
            return trainings == 2 && held is null && message == (1, isJoint ? 379 : 5000)
                ? async call => held = await TestTransaction.BeginAsync(
                    database, "LOCK TABLE simulation.training_points IN SHARE MODE", Token)
                : null;
        }, goesOn: true);
        await using var scenario = await StartAsync(trainer);
        database = scenario.Database;
        var other = await StartTrainingAsync(scenario, isJoint, stages: 1);
        await WaitForEndAsync(scenario, other);
        var id = await StartTrainingAsync(scenario, isJoint, stages: 1);
        await scenario.WaitForBlockedAsync("INSERT INTO simulation.training_points");
        Assert.HasCount(1, await ReadPointsAsync(scenario, id));

        var cancel = DeleteAsync(id);
        await Task.Delay(500, Token);
        Assert.IsFalse(cancel.IsCompleted, "It waits for the save.");
        await held!.CommitAsync(Token);
        Assert.AreEqual(HttpStatusCode.NoContent, await cancel);
        await held.DisposeAsync();

        Assert.AreSequenceEqual([$"{other} 4"], await CountAsync());
        Assert.AreSequenceEqual(GetRecord(isJoint), await ReadPointsAsync(scenario, other));
        var next = await StartTrainingAsync(scenario, isJoint, stages: 1);
        Assert.AreEqual("Completed", (await WaitForEndAsync(scenario, next)).State);
        Assert.AreSequenceEqual([$"{other} 4", $"{next} 4"], await CountAsync());
        Assert.AreEqual(HttpStatusCode.NoContent, await DeleteAsync(other));
        Assert.AreSequenceEqual([$"{next} 4"], await CountAsync());

        Task<string[]> CountAsync() => scenario.QueryAsync(
            "SELECT concat_ws(' ', training_id, count(*)) FROM simulation.training_points GROUP BY training_id ORDER BY training_id");

        async Task<HttpStatusCode> DeleteAsync(long training)
        {
            using var response = await scenario.Host.Client.DeleteAsync($"/api/trainings/{training}", Token);
            return response.StatusCode;
        }
    }

    private static byte[] ReadModel(string name) => File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", name));

    private static string[] GetRecord(bool isJoint) => isJoint ? JointPoints : HeroPoints;

    private Task<SeriesScenario> StartAsync(ScriptedTrainer trainer) =>
        SeriesScenario.StartAsync(server, Token, new() { ["Trainer:Address"] = trainer.Address });

    /// <summary>Everybody stays. The learnings are those of the two records above, in every stage the same.</summary>
    /// <param name="insteadOf">
    /// From the stage and the number of the step in it, from 1, to what is done instead of an answer. Null: the usual one.
    /// </param>
    /// <param name="goesOn">The usual answer follows.</param>
    private static Task<ScriptedTrainer> StartTrainerAsync(
        bool isJoint, Func<(int Stage, int Step), Func<ScriptedCall, Task>?>? insteadOf = null, bool goesOn = false) =>
        ScriptedTrainer.StartAsync(call =>
        {
            var (stage, step) = (0, 0);
            Dictionary<Side, Learned> learned = [];
            call.CountsLearnings = false;
            call.GetLearned = side => learned[side];
            return call.PlayAsync(isJoint ? JointModel : HeroModel, (_, _) => 5, async message =>
            {
                if (message.Step is null)
                {
                    (stage, step) = message.StartStage is null ? (stage, step) : (stage + 1, 0);
                    return false;
                }

                learned = isJoint ? GetJointLearnings(++step) : GetHeroLearning(++step);
                foreach (var side in learned.Keys)
                {
                    call.Learnings[side]++;
                }

                if (insteadOf?.Invoke((stage, step)) is not { } action)
                {
                    return false;
                }

                await action(call);
                return !goesOn;
            });
        });

    private static Dictionary<Side, Learned> GetJointLearnings(int step) => step switch
    {
        190 => new() { [Side.Hero] = new Learned { Decisions = 100, Randomness = 0 } },
        380 => new() { [Side.Enemy] = new Learned { Decisions = 100, Prediction = -3 } },
        600 => new()
        {
            [Side.Hero] = new Learned { Decisions = 100, Randomness = 0.5, Prediction = 0 },
            [Side.Enemy] = new Learned { Decisions = 100, Randomness = 1 },
        },
        _ => [],
    };

    private static Dictionary<Side, Learned> GetHeroLearning(int step) => (step / 2048, step % 2048) switch
    {
        (1, 0) => new() { [Side.Hero] = new Learned { Decisions = 100, Randomness = 0 } },
        (2, 0) => new() { [Side.Hero] = new Learned { Decisions = 100, Prediction = -3 } },
        (3, 0) => new() { [Side.Hero] = new Learned { Decisions = 100, Randomness = 0.5, Prediction = 0 } },
        (4, 0) => new() { [Side.Hero] = new Learned { Decisions = 100, Randomness = 1 } },
        _ => [],
    };

    private static async Task<long> StartTrainingAsync(SeriesScenario scenario, bool isJoint, int stages)
    {
        var (status, text, _) = await scenario.PostAsync("/trainings", new StartTrainingDto
        {
            Learns = isJoint ? "BothAtOnce" : "Hero",
            Seed = 5,
            BlockSharePercent = 0,
            ActorSpeed = 1,
            VisionRadius = 3,
            Penalty = -0.5m,
            Enemies = isJoint ? new EnemySettingsDto { Count = 2, Distance = 2, Speed = 1, VisionRadius = 3 } : new EnemySettingsDto { Count = 0 },
            EnemyRewards = isJoint ? new EnemyRewardsDto { Penalty = -0.25m } : null,
            Stages =
            [
                .. Enumerable.Repeat(
                    new StartTrainingStageDto
                    {
                        Width = 10, Height = 10, Episodes = isJoint ? 100 : 1000, MaxTurns = isJoint ? 20 : 64,
                    },
                    stages),
            ],
        });
        Assert.AreEqual(HttpStatusCode.Created, status, text);
        return JsonElement.Parse(text).GetProperty("id").GetInt64();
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

    /// <summary>Number/stage: the place, the counts, and of every side the rewards with their episodes and the two figures.</summary>
    private static async Task<string[]> ReadPointsAsync(SeriesScenario scenario, long id, int after = 0) =>
    [
        .. (await scenario.ReadAsync<TrainingPointDto[]>($"/trainings/{id}/points?after={after}")).Select(point => FormattableString.Invariant(
            $"{point.Number}/{point.Stage}: {point.TotalEpisodes} {point.TotalSteps}, {point.Episodes} {point.Exits} {point.Catches} {point.TurnLimits} {point.Steps}, ")
            + string.Join(", ", point.Sides.Select(side => FormattableString.Invariant(
                $"{side.Side} {Math.Round(side.RewardSum, 3)} {side.RewardEpisodes} {Show(side.Randomness)} {Show(side.Prediction)}")))),
    ];

    private static string Show(double? value) => value is { } given ? FormattableString.Invariant($"{given}") : "-";
}
