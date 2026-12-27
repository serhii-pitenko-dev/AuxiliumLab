using System.Net;
using System.Text.RegularExpressions;
using AiSandBox.Api.Dtos;
using static AiSandBox.IntegrationTests.PointsTraining;

namespace AiSandBox.IntegrationTests;

/// <summary>
/// Spec 0019, AC-5 and AC-6: which points of a training are in the real database after every kind of end. The trainings are
/// those of <see cref="PointsTraining"/>; a lost database is in LostTrainingPointsTests of the heavy tests.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class TrainingPointsStorageTests
{
    private static PostgresServer server = null!;

    public required TestContext TestContext { get; init; }

    private CancellationToken Token => TestContext.CancellationToken;

    [ClassInitialize]
    public static async Task GetServer(TestContext context) =>
        server = await PostgresServer.GetSharedAsync(context.CancellationToken);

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

        var training = await WaitForEndAsync(scenario, id, Token);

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

        var training = await WaitForEndAsync(scenario, id, Token);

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
        var training = await WaitForEndAsync(scenario, id, Token);
        Assert.AreEqual("Completed", training.State);

        // Spec 0021: nobody is blocked. Without enemies 1,024 episodes of 64 steps have ended, and the latest 1,000 count.
        var stage = training.Stages[0];
        Assert.AreEqual(
            (new CountedShareDto(0, isJoint ? 2080 : 64_000), new CountedShareDto(0, 0), new CountedShareDto(0, isJoint ? 4160 : 0)),
            (stage.BlockedSteps, stage.WalkedIntoEnemy, stage.EnemiesInEachOthersWay));
        Assert.AreSequenceEqual(
            [isJoint ? "0 0 4160 0" : "0 0 0 0"],
            await scenario.QueryAsync(
                """
                SELECT concat_ws(' ', sum(blocked_steps), sum(walked_into_enemy), sum(enemy_steps), sum(enemy_steps_blocked_by_enemy))
                FROM simulation.training_points
                """));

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
        await WaitForEndAsync(scenario, other, Token);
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
        Assert.AreEqual("Completed", (await WaitForEndAsync(scenario, next, Token)).State);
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

    private Task<SeriesScenario> StartAsync(ScriptedTrainer trainer) =>
        SeriesScenario.StartAsync(server, Token, new() { ["Trainer:Address"] = trainer.Address });
}
