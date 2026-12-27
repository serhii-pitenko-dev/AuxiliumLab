using AiSandBox.Simulation.Contracts;
using AiSandBox.Simulation.Domain;

namespace AiSandBox.Simulation.UnitTests;

/// <summary>When a point is made and what is in it (spec 0019, requirements 1 to 4). The numbers are calculated by hand.</summary>
[TestClass]
public sealed class PointRecorderTests
{
    private static readonly Dictionary<ActorSide, LearningFigures> Nobody = [];

    /// <summary>
    /// A stage of 1,000 episodes needs 10 for a point. Its first point has two learnings of the hero, the second one is late, and
    /// the stage ends between two learnings. The next stage goes on with the numbers and places.
    /// </summary>
    [TestMethod]
    public void PointsAddUpEverythingOnce()
    {
        var recorder = new PointRecorder(7, [ActorSide.Hero, ActorSide.Enemy]);
        recorder.StartStage(1, episodes: 1000);

        // The first of these was without an enemy.
        recorder.AddEpisode(Ended(EpisodeOutcome.ExitReached, steps: 10), Rewards(hero: 1));
        Add(recorder, 2, EpisodeOutcome.ExitReached, steps: 10, hero: 1, enemies: -1);
        Add(recorder, 2, EpisodeOutcome.Caught, steps: 5, hero: -1, enemies: 2);
        Add(recorder, 1, EpisodeOutcome.TurnLimitReached, steps: 20, hero: -0.5, enemies: 0);
        Assert.IsNull(recorder.EndMessage(Learned(hero: new(100, 1, -3)), Milliseconds(1000)), "6 episodes");
        Add(recorder, 4, EpisodeOutcome.TurnLimitReached, steps: 20, hero: -0.5, enemies: 0);
        var first = recorder.EndMessage(Learned(new(300, 0.5, 1), new(200, 0.75, null)), Milliseconds(1500.9));

        Add(recorder, 15, EpisodeOutcome.ExitReached, steps: 2, hero: 0.25, enemies: -0.5);
        Assert.IsNull(recorder.EndMessage(Nobody, Milliseconds(1600)), "Nobody has learned.");
        var second = recorder.EndMessage(Learned(hero: null, enemies: new(256, null, 0)), Milliseconds(1700));

        Assert.IsNull(recorder.EndMessage(Learned(hero: new(50, 0.5, 0.5)), Milliseconds(1750)), "0 episodes");
        Add(recorder, 3, EpisodeOutcome.Caught, steps: 1, hero: -2, enemies: 1.5);
        var third = recorder.EndStage(Nobody, Milliseconds(1800));

        // Needs 2 of 101 episodes.
        recorder.StartStage(2, episodes: 101);
        Assert.IsNull(recorder.EndStage(Nobody, Milliseconds(1800)), "Nothing has happened.");
        Add(recorder, 1, EpisodeOutcome.ExitReached, steps: 4, hero: 3, enemies: -3);
        Assert.IsNull(recorder.EndMessage(Learned(hero: new(60, 0.25, null)), Milliseconds(1900)), "1 episode");
        var fourth = recorder.EndStage(Learned(hero: null, enemies: new(70, 1, 1)), Milliseconds(2000));

        // Hero: 3 x 1 - 2 x 1 - 5 x 0.5, and of 100 and 300 decisions (100 + 150) / 400 and (-300 + 300) / 400.
        // Enemies: -2 x 1 + 2 x 2 in 9 episodes.
        AssertPoint(first, 1, 1, 1500, (10, 140), (10, 3, 2, 5, 140), new(-1.5, 10, 0.625, 0), new(2, 9, 0.75, null));
        AssertPoint(second, 2, 1, 1700, (25, 170), (15, 15, 0, 0, 30), new(3.75, 15, null, null), new(-7.5, 15, null, 0));
        AssertPoint(third, 3, 1, 1800, (28, 173), (3, 0, 3, 0, 3), new(-6, 3, 0.5, 0.5), new(4.5, 3, null, null));
        AssertPoint(fourth, 4, 2, 2000, (29, 177), (1, 1, 0, 0, 4), new(3, 1, 0.25, null), new(-3, 1, 1, 1));
    }

    /// <summary>Spec 0021, AC-17: sums, so that a short episode does not count as much as a long one.</summary>
    [TestMethod]
    public void CollisionsOfAPointAreSums()
    {
        var recorder = new PointRecorder(7, [ActorSide.Hero]);
        recorder.StartStage(1, episodes: 100);
        recorder.AddEpisode(
            new EpisodeResult(EpisodeOutcome.Caught, 1, 10, 5, 1, 1)
            {
                AllSteps = 30, WalkedIntoEnemy = true, EnemyStepsBlockedByEnemy = 4,
            },
            Rewards(hero: 1));
        recorder.AddEpisode(
            new EpisodeResult(EpisodeOutcome.TurnLimitReached, 1, 90, 0, 1, 1) { AllSteps = 95, EnemyStepsBlockedByEnemy = 1 },
            Rewards(hero: 1));

        var first = recorder.EndMessage(Learned(hero: new(2, 0.5, 0.5)), Milliseconds(1))!;
        Add(recorder, 1, EpisodeOutcome.ExitReached, steps: 3, hero: 1, enemies: null);
        var second = recorder.EndStage(Nobody, Milliseconds(2))!;

        Assert.AreEqual((100L, new CollisionSums(5, 1, 25, 5)), (first.Steps, first.Collisions));
        Assert.AreEqual((3L, CollisionSums.Zero), (second.Steps, second.Collisions));
    }

    /// <summary>
    /// With a learning after every episode. The rest is what the last point does not cover: 101 episodes are 50 points of 2 and 1.
    /// </summary>
    [TestMethod]
    [DataRow(100, 100, 1L)]
    [DataRow(101, 51, 1L)]
    [DataRow(250, 84, 1L)]
    [DataRow(1_000_000, 100, 10_000L)]
    public void StageHasAboutAHundredPointsAtMost(int episodes, int expected, long last)
    {
        var recorder = new PointRecorder(7, [ActorSide.Hero]);
        recorder.StartStage(1, episodes);
        var points = new List<TrainingPoint>();
        var learned = Learned(hero: new(2, 0.5, 0.5));
        for (var episode = 0; episode < episodes; episode++)
        {
            Add(recorder, 1, EpisodeOutcome.Caught, steps: 20_000, hero: -1, enemies: null);
            if (recorder.EndMessage(learned, default) is { } point)
            {
                points.Add(point);
            }
        }

        if (recorder.EndStage(Nobody, default) is { } rest)
        {
            points.Add(rest);
        }

        Assert.HasCount(expected, points);
        Assert.AreEqual(last, points[^1].Episodes);
        Assert.AreEqual(episodes, points.Sum(point => point.Episodes));
        Assert.AreEqual((episodes, episodes * 20_000L), (points[^1].TotalEpisodes, points[^1].TotalSteps));
        Assert.IsTrue(points.TrueForAll(point => point.Enemies is null));
    }

    /// <summary>AC-3: 100 and 300 decisions with these predictions, null: not finite. The randomness is always there.</summary>
    [TestMethod]
    [DataRow(-3.0, 1.0, 0.0)]
    [DataRow(-3.0, null, -3.0)]
    [DataRow(null, 1.0, 1.0)]
    [DataRow(null, null, null)]
    public void MissingFigureIsLeftOutWithItsWeight(double? first, double? second, double? expected)
    {
        foreach (var side in new[] { ActorSide.Hero, ActorSide.Enemy })
        {
            var recorder = new PointRecorder(7, [ActorSide.Hero, ActorSide.Enemy]);
            recorder.StartStage(1, episodes: 200);
            Add(recorder, 1, EpisodeOutcome.Caught, steps: 1, hero: 0, enemies: 0);
            Assert.IsNull(recorder.EndMessage(new Dictionary<ActorSide, LearningFigures> { [side] = new(100, 0.2, first) }, default));
            Add(recorder, 1, EpisodeOutcome.Caught, steps: 1, hero: 0, enemies: 0);
            var point = recorder.EndMessage(new Dictionary<ActorSide, LearningFigures> { [side] = new(300, 0.6, second) }, default)!;

            // (20 + 180) / 400.
            var own = point.GetSide(side)!;
            Assert.AreEqual(0.5, own.Randomness!.Value, 1e-12);
            Assert.AreEqual(expected, own.Prediction);
            var other = point.GetSide(side == ActorSide.Hero ? ActorSide.Enemy : ActorSide.Hero)!;
            Assert.AreEqual((null, null), (other.Randomness, other.Prediction));
        }
    }

    /// <summary>AC-2: 1 of one enemy, then 1, 0 and 0 of three. An episode without one changes nothing, and alone gives no value.</summary>
    [TestMethod]
    public void EpisodeWithoutAnEnemyIsNotInTheAverageOfTheirRewards()
    {
        var recorder = new PointRecorder(7, [ActorSide.Hero, ActorSide.Enemy]);
        recorder.StartStage(1, episodes: 300);
        Add(recorder, 1, EpisodeOutcome.Caught, steps: 1, hero: -1, enemies: 1);
        Add(recorder, 1, EpisodeOutcome.ExitReached, steps: 1, hero: 1, enemies: null);
        Add(recorder, 1, EpisodeOutcome.Caught, steps: 1, hero: -1, enemies: (1.0 + 0 + 0) / 3);
        var learned = Learned(hero: new(2, 1, 1));
        var mixed = recorder.EndMessage(learned, default)!;
        Add(recorder, 3, EpisodeOutcome.ExitReached, steps: 1, hero: 1, enemies: null);
        var without = recorder.EndMessage(learned, default)!;

        Assert.AreEqual(2 / 3.0, mixed.Enemies!.RewardSum / mixed.Enemies.RewardEpisodes, 1e-12);
        Assert.AreEqual((3L, 3L, 2L), (mixed.Episodes, mixed.Hero!.RewardEpisodes, mixed.Enemies.RewardEpisodes));
        Assert.AreEqual((3L, 3L, 0L), (without.Episodes, without.Hero!.RewardEpisodes, without.Enemies!.RewardEpisodes));
    }

    /// <summary>AC-1: when the last learning has covered everything, the stage ends without another point, and the next begins anew.</summary>
    [TestMethod]
    public void LearningsAfter6And4And15AndNoMoreEpisodesGiveThreePoints()
    {
        var recorder = new PointRecorder(7, [ActorSide.Hero]);
        recorder.StartStage(1, episodes: 1000);
        var points = new List<TrainingPoint?>();
        foreach (var count in new[] { 6, 4, 15, 0 })
        {
            Add(recorder, count, EpisodeOutcome.ExitReached, steps: 3, hero: 1, enemies: null);
            points.Add(recorder.EndMessage(Learned(hero: new(10, count / 100.0, null)), default));
        }

        points.Add(recorder.EndStage(Nobody, default));
        Assert.AreSequenceEqual(
            [null, (1, 10L, 10L, 30L), (2, 15L, 25L, 75L), null, (3, 0L, 25L, 75L)],
            points.Select(point => point is null
                ? ((int, long, long, long)?)null : (point.Number, point.Episodes, point.TotalEpisodes, point.TotalSteps)));
        Assert.AreEqual(0.05, points[1]!.Hero!.Randomness!.Value, 1e-12);
        Assert.AreEqual(new PointOfSide(0, 0, 0, null), points[4]!.Hero);

        // Here the last learning makes a point itself.
        recorder.StartStage(2, episodes: 1000);
        Add(recorder, 10, EpisodeOutcome.Caught, steps: 1, hero: -1, enemies: null);
        Assert.AreEqual((4, 2, 35L), Describe(recorder.EndMessage(Learned(hero: new(10, 1, 1)), default)!));
        Assert.IsNull(recorder.EndStage(Nobody, default));

        // Nobody learns at all.
        recorder.StartStage(3, episodes: 100);
        Add(recorder, 100, EpisodeOutcome.Caught, steps: 1, hero: -1, enemies: null);
        Assert.IsNull(recorder.EndMessage(Nobody, default));
        Assert.AreEqual((5, 3, 135L), Describe(recorder.EndStage(Nobody, default)!));

        static (int, int, long) Describe(TrainingPoint point) => (point.Number, point.Stage, point.TotalEpisodes);
    }

    private static void AssertPoint(
        TrainingPoint? point,
        int number,
        int stage,
        long milliseconds,
        (long, long) place,
        (long, long, long, long, long) counts,
        PointOfSide hero,
        PointOfSide enemies)
    {
        Assert.IsNotNull(point);
        Assert.AreEqual(
            (7L, number, stage, milliseconds), (point.TrainingId, point.Number, point.Stage, point.RunningMilliseconds));
        Assert.AreEqual(place, (point.TotalEpisodes, point.TotalSteps));
        Assert.AreEqual(counts, (point.Episodes, point.Exits, point.Catches, point.TurnLimits, point.Steps));
        Assert.AreEqual(hero, point.Hero);
        Assert.AreEqual(enemies, point.Enemies);
    }

    private static void Add(
        PointRecorder recorder, int count, EpisodeOutcome outcome, int steps, double hero, double? enemies)
    {
        for (var episode = 0; episode < count; episode++)
        {
            recorder.AddEpisode(Ended(outcome, steps), Rewards(hero, enemies));
        }
    }

    private static EpisodeResult Ended(EpisodeOutcome outcome, int steps) =>
        new(outcome, Turns: 1, steps, BlockedSteps: 0, Seed: 0, ShortestPath: 1);

    private static Dictionary<ActorSide, double> Rewards(double hero, double? enemies = null)
    {
        var rewards = new Dictionary<ActorSide, double> { [ActorSide.Hero] = hero };
        if (enemies is { } given)
        {
            rewards.Add(ActorSide.Enemy, given);
        }

        return rewards;
    }

    private static Dictionary<ActorSide, LearningFigures> Learned(LearningFigures? hero, LearningFigures? enemies = null)
    {
        var learned = new Dictionary<ActorSide, LearningFigures>();
        if (hero is not null)
        {
            learned.Add(ActorSide.Hero, hero);
        }

        if (enemies is not null)
        {
            learned.Add(ActorSide.Enemy, enemies);
        }

        return learned;
    }

    private static TimeSpan Milliseconds(double value) => TimeSpan.FromMilliseconds(value);
}
