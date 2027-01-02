using AiSandBox.Api.Dtos;
using AiSandBox.SharedKernel;
using AiSandBox.UI.Web.Features.Training.Start;
using Microsoft.Extensions.Time.Testing;

namespace AiSandBox.UI.Web.UnitTests.Features.Training;

/// <summary>
/// Spec 0022, T-8: one list of stages is checked and calculated with the values of several trainings, whatever the form itself has.
/// </summary>
[TestClass]
public sealed class TrainingConditionsTests
{
    private readonly TrainingForm form = new(
        TestData.Options, TestData.ProposedStages, new UI.Web.Api.CommandSender(new FakeApi(), new FakeTimeProvider(TestData.Now)));

    private readonly TrainingValues defaults = TrainingValues.GetDefaults(TestData.Options);

    [TestMethod]
    public void StageIsCalculatedWithTheValuesOfEveryTraining()
    {
        var stage = form.Stages[0];
        stage.MaxTurns = 1_000;
        var slow = Create(defaults with { ActorSpeed = 1, Penalty = -1, WallPenalty = -0.005m });
        var fast = Create(defaults with { ActorSpeed = 2, Penalty = -2, WallPenalty = -0.005m });

        Assert.AreEqual((1_000, 2_000), (GetLongest(slow), GetLongest(fast)));
        Assert.AreEqual((-0.001m, -0.001m), (GetPerStep(slow), GetPerStep(fast)));
        Assert.AreEqual((3_000, 6_000), (slow.GetStepsPerGame(stage), fast.GetStepsPerGame(stage)));
        Assert.AreEqual((5, 2), (slow.GetGames(stage), fast.GetGames(stage)));
        Assert.AreEqual((-0.005m, 1_000, 1), slow.GetHighestWallCost(ActorSides.Hero));
        Assert.AreEqual((-0.005m, 1_000, 2), fast.GetHighestWallCost(ActorSides.Hero));
        Assert.AreEqual(3_000, stage.GetLongestEpisode(ActorSides.Hero), "The form has its own values.");

        int? GetLongest(TrainingConditions training) => training.GetLongestEpisode(stage, ActorSides.Hero);

        decimal? GetPerStep(TrainingConditions training) => training.GetPenaltyPerStep(stage, ActorSides.Hero);
    }

    /// <summary>The form has no enemies, and the typed number holds for both trainings.</summary>
    [TestMethod]
    public void StageIsCheckedWithTheValuesOfEveryTraining()
    {
        var stage = form.Stages[0];
        stage.TypedEnemyCount = 9;
        var values = defaults with { EnemyValue = 3, EnemyDistance = 9 };
        var (free, blocked) = (Create(values with { BlockSharePercent = 0 }), Create(values with { BlockSharePercent = 20 }));

        Assert.IsNull(free.GetEnemyCountError(stage, 9));
        Assert.AreEqual("At most 8 are possible.", blocked.GetEnemyCountError(stage, 9));
        Assert.IsFalse(stage.WithEnemies);

        var many = Create(values with { EnemyValue = 9 });
        Assert.AreEqual((9, 6, 18), (many.GetEnemyCount(stage), free.GetEnemyCount(form.Stages[1]), many.GetEnemyCount(form.Stages[1])));
    }

    private TrainingConditions Create(TrainingValues values) => new(
        TestData.Options, TestData.Options.Training.Modes[0], EnemyWay.Per10x10BySide, values, form.Stages);
}
