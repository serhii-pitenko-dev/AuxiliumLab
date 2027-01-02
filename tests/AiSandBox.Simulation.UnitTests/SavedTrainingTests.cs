using AiSandBox.Simulation.Application.Queries;
using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.UnitTests;

/// <summary>Spec 0021, requirement 43: the average time per episode of a saved training and its stages.</summary>
[TestClass]
public sealed class SavedTrainingTests
{
    /// <summary>The average of the training is not the one of its stages: a stage with more episodes counts more.</summary>
    [TestMethod]
    public void TimePerEpisodeIsExact()
    {
        var training = Create(Stage(1, 300, 0.75), Stage(2, 100, 1.25), Stage(3, 0, 0)).ToProgress(timeLeft: null);

        Assert.AreSequenceEqual(new double?[] { 0.0025, 0.0125, null }, training.Stages.Select(stage => stage.SecondsPerEpisode));
        Assert.AreEqual(0.005, training.SecondsPerEpisode);
        Assert.AreEqual(2, training.RunningSeconds);
    }

    [TestMethod]
    public void WithoutAnEndedEpisodeThereIsNone()
    {
        var training = Create(Stage(1, 0, 12.5)).ToProgress(timeLeft: null);

        Assert.IsNull(training.SecondsPerEpisode);
        Assert.IsNull(training.Stages[0].SecondsPerEpisode);
    }

    /// <summary>
    /// 1,234,567 ticks for 7 episodes and 9,999,999 for 3. Each stage shows 0 s, both together 1 s, and the average of the training is
    /// neither that of the shown seconds nor that of the two averages.
    /// </summary>
    [TestMethod]
    public void TimePerEpisodeUsesEveryTickOfEveryStage()
    {
        var training = Create(Stage(1, 7, 0.1234567), Stage(2, 3, 0.9999999)).ToProgress(timeLeft: null);

        Assert.AreSequenceEqual([0L, 0L], training.Stages.Select(stage => stage.RunningSeconds));
        Assert.AreEqual(1, training.RunningSeconds);
        Assert.AreEqual(0.0176366714, training.Stages[0].SecondsPerEpisode!.Value, 1e-9);
        Assert.AreEqual(0.3333333, training.Stages[1].SecondsPerEpisode!.Value, 1e-9);
        Assert.AreEqual(0.11234566, training.SecondsPerEpisode!.Value, 1e-9);
    }

    internal static SavedStage Stage(int number, long episodes, double seconds) => new()
    {
        Number = number,
        Settings = new TrainingStageSettings(10, 10, 100, 200),
        Games = 8,
        StepsPerGame = 2048,
        State = TrainingStageState.Running,
        Episodes = episodes,
        LatestEpisodes = 0,
        LatestWon = 0,
        LatestWonSteps = 0,
        LatestCaught = 0,
        LatestSteps = null,
        LatestCollisions = null,
        GamesWithFewerEnemies = null,
        RunningTime = TimeSpan.FromSeconds(seconds),
    };

    internal static SavedTraining Create(params SavedStage[] stages) => new()
    {
        Id = 1,
        Name = "Mine",
        Experiment = null,
        State = TrainingState.Running,
        Settings = new TrainingSettings(),
        Seed = 1,
        Stages = stages,
        Trainer = null,
        Created = default,
        Started = null,
        Ended = null,
        ThresholdNotReached = false,
        Failure = null,
        HeroLearnings = null,
        EnemyLearnings = null,
        HeroModelStage = null,
        EnemyModelStage = null,
        OpponentName = null,
        DeletedOpponentName = null,
        Points = 0,
    };
}
