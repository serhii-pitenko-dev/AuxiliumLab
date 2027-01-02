using System.Text.Json;
using AiSandBox.Api.Dtos;
using AiSandBox.SharedKernel;
using AiSandBox.UI.Web.Api;
using AiSandBox.UI.Web.Features.EpisodeForms;
using AiSandBox.UI.Web.Features.Training.Start;
using Microsoft.Extensions.Time.Testing;

namespace AiSandBox.UI.Web.UnitTests.Features.Training;

/// <summary>
/// Forms of a new training that are filled in many ways, and the requests that they send. It uses only what the form had before
/// spec 0022, so the same file was compiled at commit 4e9eab5 to record <c>Fixtures/training-requests-0023.txt</c>.
/// </summary>
internal static class TrainingRequests
{
    private static readonly ModelList Models = CreateModels();

    private static readonly (string Name, Action<TrainingForm> Fill)[] Forms =
    [
        ("untouched", _ => { }),
        ("hero, everything changed", form =>
        {
            SetCommon(form);
            SetRewards(form);
            form.Seed = -5;
            form.ThresholdPercent = 71;
            form.Name = "Mine";
        }),
        ("hero against a model, percent of cells, marks and a typed number", form =>
        {
            SetEnemies(form, EnemyWay.PercentOfCells, 2.5m);
            form.ChooseForEnemies(BrainChoice.Of(TestData.EnemyModel.Id), Models);
            form.Stages[0].IsMarked = false;
            form.Stages[2].TypedEnemyCount = 4;
        }),
        ("hero against another brain, fixed number, kept threshold", form =>
        {
            SetEnemies(form, EnemyWay.FixedNumber, 3);
            form.ChooseForEnemies(new BrainChoice("Random"), Models);
            form.KeepThreshold();
            form.CaughtPenalty = -2.25m;
        }),
        ("value of the enemies back to 0", form =>
        {
            SetEnemies(form, EnemyWay.PercentOfCells, 2.5m);
            form.SetEnemyValue(0);
        }),
        ("enemies, defaults", form => form.SetMode("Enemies")),
        ("enemies against a model, everything changed", form =>
        {
            form.SetMode("Enemies");
            SetCommon(form);
            SetEnemies(form, EnemyWay.PercentOfCells, 1.5m);
            SetRewards(form);
            form.Choose(BrainChoice.Of(TestData.Model.Id), Models);
            form.ThresholdPercent = 42;
        }),
        ("in turns, everything changed", form =>
        {
            form.SetMode("BothInTurns");
            SetCommon(form);
            SetEnemies(form, EnemyWay.FixedNumber, 2);
            SetRewards(form);
            form.LearningsPerPhase = 7;
        }),
        ("at once, changed stages", form =>
        {
            form.SetMode("BothAtOnce");
            SetRewards(form);
            form.AddBelow(form.Stages[0]);
            (form.Stages[1].Width, form.Stages[1].Height, form.Stages[1].MaxTurns) = (15, 12, 345);
            form.Remove(form.Stages[2]);
            form.EpisodesPerStage = 1234;
            form.ApplyEpisodesPerStage();
            form.Stages[0].Episodes = 700;
        }),
        ("who learns changed and changed back", form =>
        {
            SetEnemies(form, EnemyWay.FixedNumber, 3);
            SetRewards(form);
            form.SetMode("Enemies");
            form.SetMode("Hero");
        }),
    ];

    /// <param name="prepare">What else happens to a form before it is sent.</param>
    /// <returns>The name of every form and its request, one line each.</returns>
    public static async Task<IReadOnlyList<string>> SendAllAsync(Action<TrainingForm> prepare)
    {
        List<string> lines = [];
        foreach (var (name, fill) in Forms)
        {
            var api = new FakeApi();
            var form = new TrainingForm(
                TestData.Options, TestData.ProposedStages, new CommandSender(api, new FakeTimeProvider(TestData.Now)));
            StartTrainingDto? sent = null;
            api.StartTraining = (training, _, _) =>
            {
                sent = training;
                return Task.FromResult(new TrainingStartedDto(3, "Mine", 5));
            };
            fill(form);
            prepare(form);
            await form.StartAsync();
            lines.Add(name);
            lines.Add(JsonSerializer.Serialize(sent, JsonSerializerOptions.Web));
        }

        return lines;
    }

    private static void SetCommon(TrainingForm form) =>
        (form.BlockSharePercent, form.ActorSpeed, form.VisionRadius) = (11, 4, 7);

    private static void SetEnemies(TrainingForm form, EnemyWay way, decimal value)
    {
        form.SetEnemyWay(way);
        form.SetEnemyValue(value);
        (form.EnemyDistance, form.EnemySpeed, form.EnemyVisionRadius) = (6, 3, 8);
    }

    private static void SetRewards(TrainingForm form)
    {
        (form.ExitReward, form.CaughtPenalty, form.Penalty, form.WallPenalty) = (2.5m, -3.25m, -0.75m, -0.0125m);
        (form.CatchReward, form.CatchBonus, form.ExitPenalty, form.EnemyPenalty, form.EnemyWallPenalty) =
            (4, 0.5m, -1.5m, -2, -0.005m);
    }

    private static ModelList CreateModels()
    {
        var models = new ModelList();
        models.Show([TestData.Model, TestData.EnemyModel]);
        return models;
    }
}
