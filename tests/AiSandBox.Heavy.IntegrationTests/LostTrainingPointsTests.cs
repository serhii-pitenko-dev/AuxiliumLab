using System.Globalization;
using AiSandBox.Api.Dtos;
using Serilog.Events;
using static AiSandBox.IntegrationTests.PointsTraining;

namespace AiSandBox.Heavy.IntegrationTests;

/// <summary>
/// Spec 0019, AC-6: which points of a training are in the real database after the connection was lost during a save. The trainings
/// are those of <see cref="PointsTraining"/>; the other kinds of end are in TrainingPointsStorageTests.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class LostTrainingPointsTests
{
    private static PostgresServer server = null!;

    public required TestContext TestContext { get; init; }

    private CancellationToken Token => TestContext.CancellationToken;

    [ClassInitialize]
    public static async Task GetServer(TestContext context) =>
        server = await PostgresServer.GetSharedAsync(context.CancellationToken);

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
        await WaitForEndAsync(scenario, id, Token);
        Assert.AreSequenceEqual(GetRecord(isJoint), await ReadPointsAsync(scenario, id));

        Task WaitForWarningAsync(string text) => SeriesHost.WaitUntilAsync(
            () => Task.FromResult((
                scenario.Events.Any(entry => entry.Level >= LogEventLevel.Warning
                    && entry.RenderMessage(CultureInfo.InvariantCulture).Contains(text, StringComparison.OrdinalIgnoreCase)),
                $"Not in the log: {text}")),
            Token);
    }
}
