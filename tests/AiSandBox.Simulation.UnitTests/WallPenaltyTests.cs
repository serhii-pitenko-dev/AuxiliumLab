using AiSandBox.Simulation.Application;
using AiSandBox.Simulation.Application.Trainings;
using AiSandBox.Simulation.Contracts;
using AiSandBox.Simulation.Domain;
using AiSandBox.Tests.Shared;
using Microsoft.Extensions.Logging.Abstractions;

namespace AiSandBox.Simulation.UnitTests;

/// <summary>
/// The price of a hit into a wall (spec 0023, requirements 10 to 12). How worlds are written: <see cref="TextWorld"/>.
/// </summary>
[TestClass]
public sealed class WallPenaltyTests
{
    private const int MaxTurns = 100;
    private const int Radius = 5;

    private static readonly ActorId Hero = new(1);
    private static readonly ActorId First = new(101);
    private static readonly ActorId Second = new(102);

    public required TestContext TestContext { get; init; }

    /// <summary>AC-15: twice into the block, once over the edge, then around the block to the exit.</summary>
    [TestMethod]
    [DataRow(-0.005)]
    [DataRow(0)]
    public async Task HitsOfTheHeroAreAddedToTheirOwnDecisions(double price)
    {
        var rewards = await PlayAsync(
            "A#.E/....",
            TrainingDefaults.Get(LearningMode.Hero, 0) with { WallPenalty = (decimal)price },
            MaxTurns,
            ActorAction.Right, ActorAction.Right, ActorAction.Up, ActorAction.DownRight, ActorAction.Right, ActorAction.UpRight);

        const double step = -1.0 / 300;
        AssertRewards([step + price, step + price, step + price, step, step, step + 1], rewards[Hero]);
        Assert.AreEqual((6 * step) + (3 * price) + 1, rewards[Hero].Sum(reward => (double)reward), 1e-6);
    }

    /// <summary>
    /// AC-16 and AC-17: both enemies stand in each other's way, one tries the exit and one stays. In the last turn the first one hits
    /// the edge, and then the other one catches the hero, which has hit the edge too.
    /// </summary>
    [TestMethod]
    public async Task OnlyWallsHaveAPriceAndOnlyForTheActorThatHitsThem()
    {
        var settings = TrainingDefaults.Get(LearningMode.BothAtOnce, 2);
        var rewards = await PlayAsync(
            "E#1./..2./A...",
            settings with
            {
                ActorSpeed = 1, WallPenalty = -0.25m, EnemyRewards = settings.EnemyRewards! with { WallPenalty = -0.5m },
            },
            MaxTurns,
            ActorAction.Left, ActorAction.Left, ActorAction.Down, ActorAction.Right, ActorAction.Right,
            ActorAction.Stay, ActorAction.Up, ActorAction.Right, ActorAction.Up, ActorAction.UpLeft,
            ActorAction.Left, ActorAction.Stay, ActorAction.DownLeft, ActorAction.UpLeft,
            ActorAction.Left, ActorAction.Left, ActorAction.Up, ActorAction.DownLeft);

        AssertRewards([-0.26, -0.01, -0.26, -1.26], rewards[Hero]);

        // Down was into the other enemy, which has moved away before the next decision.
        AssertRewards([-0.505, -0.005, -0.505, -0.005, -0.01, -0.005, 0.495], rewards[First]);
        AssertRewards([-0.005, -0.505, -0.005, -0.005, -0.005, -0.005, 1.195], rewards[Second]);
    }

    /// <summary>AC-17: the same step is the hit and the end.</summary>
    [TestMethod]
    public async Task HitInTheLastStepIsPaidOnce()
    {
        var rewards = await PlayAsync(
            "A.E", new TrainingSettings { ActorSpeed = 2, WallPenalty = -0.0001m }, maxTurns: 1, ActorAction.Right, ActorAction.Up);

        AssertRewards([-0.5, -0.5001], rewards[Hero]);
    }

    /// <summary>
    /// Two whole trainings of both sides that differ only in the prices, with eight games at once and the same ids in each. Without
    /// blocks a hit is a step over the edge, which the test sees in the messages.
    /// </summary>
    [TestMethod]
    public async Task PricesChangeNothingButTheRewardsOfTheHits()
    {
        const decimal ofHero = -0.0005m;
        const decimal ofEnemies = -0.25m;
        var (free, freePoints) = await TrainAsync(0, 0);
        var (priced, pricedPoints) = await TrainAsync(ofHero, ofEnemies);

        Assert.HasCount(free.Count, priced);
        var open = new Dictionary<(int Game, ActorId Actor), (ActorSide Side, bool IsHit)>();
        var hits = new Dictionary<(int Game, ActorId Actor), int>();
        var hitsOfEnded = new Dictionary<ActorSide, int> { [ActorSide.Hero] = 0, [ActorSide.Enemy] = 0 };
        var paidAtTheEnd = 0;
        foreach (var (before, now) in free.Zip(priced))
        {
            Assert.HasCount(before.Completed.Length, now.Completed);
            foreach (var (old, decision) in before.Completed.Zip(now.Completed))
            {
                var key = (decision.Game, decision.ActorId);
                var (side, isHit) = open[key];
                if (isHit)
                {
                    var price = side == ActorSide.Hero ? ofHero : ofEnemies;
                    Assert.AreEqual(old.Reward + (double)price, decision.Reward, 1e-6);
                    Assert.AreEqual(old, decision with { Reward = old.Reward });
                    hits[key] = hits.GetValueOrDefault(key) + 1;
                    paidAtTheEnd += decision.Ended ? 1 : 0;
                }
                else
                {
                    Assert.AreEqual(old, decision);
                }

                if (decision.Ended)
                {
                    hits.Remove(key, out var ofEpisode);
                    hitsOfEnded[side] += ofEpisode;
                }
            }

            Assert.HasCount(before.Deciders.Length, now.Deciders);
            foreach (var (old, actor) in before.Deciders.Zip(now.Deciders))
            {
                Assert.AreEqual((old.Game, old.ActorId, old.Side), (actor.Game, actor.ActorId, actor.Side));
                Assert.AreSequenceEqual(old.Input.ToArray(), actor.Input.ToArray());
                open[(actor.Game, actor.ActorId)] = (actor.Side, IsOverTheEdge(actor.Input.Span, Wander(actor.Input.Span)));
            }
        }

        Assert.IsGreaterThan(0, paidAtTheEnd);
        Assert.IsTrue(hitsOfEnded.Values.All(count => count > 0));

        // An episode has the average of its two enemies.
        Assert.AreEqual(hitsOfEnded[ActorSide.Hero] * (double)ofHero, GetDifference(ActorSide.Hero), 0.001);
        Assert.AreEqual(hitsOfEnded[ActorSide.Enemy] * (double)ofEnemies / 2, GetDifference(ActorSide.Enemy), 0.001);

        double GetDifference(ActorSide side) => GetSum(pricedPoints, side) - GetSum(freePoints, side);
    }

    [TestMethod]
    [DataRow("0")]
    [DataRow("-0.0001")]
    [DataRow("-1")]
    [DataRow("-0.00500")]
    public void PriceWithinItsLimitsIsAccepted(string text)
    {
        var price = decimal.Parse(text, System.Globalization.CultureInfo.InvariantCulture);
        var settings = TrainingDefaults.Get(LearningMode.BothInTurns, 1);

        TrainingSettingsValidator.CheckCommon(
            settings with { WallPenalty = price, EnemyRewards = settings.EnemyRewards! with { WallPenalty = price } });
    }

    [TestMethod]
    [DataRow("0.1", "must be from -1 to 0")]
    [DataRow("-1.0001", "must be from -1 to 0")]
    [DataRow("-0.00001", "at most 4 decimals")]
    public void PriceOutsideItsLimitsIsRefusedWithItsWholeValue(string text, string problem)
    {
        var price = decimal.Parse(text, System.Globalization.CultureInfo.InvariantCulture);
        var settings = TrainingDefaults.Get(LearningMode.BothInTurns, 1);

        AssertRefused(settings with { WallPenalty = price }, "WallPenalty", text, problem);
        AssertRefused(
            settings with { EnemyRewards = settings.EnemyRewards! with { WallPenalty = price } },
            "EnemyRewards.WallPenalty",
            text,
            problem);
    }

    [TestMethod]
    public void PriceIsGivenExactlyForASideThatLearns()
    {
        AssertRefused(TrainingDefaults.Get(LearningMode.Enemies, 1) with { WallPenalty = 0 }, "WallPenalty", "no meaning");
        AssertRefused(new TrainingSettings { WallPenalty = null }, "WallPenalty", "missing");
    }

    private static void AssertRefused(TrainingSettings settings, string setting, params string[] parts)
    {
        var refusal = Assert.ThrowsExactly<InvalidEpisodeSetupException>(() => TrainingSettingsValidator.CheckCommon(settings));
        Assert.AreEqual(setting, refusal.Setting);
        foreach (var part in parts)
        {
            Assert.Contains(part, refusal.Message);
        }
    }

    private static void AssertRewards(double[] expected, List<float> actual)
    {
        Assert.HasCount(expected.Length, actual);
        foreach (var (wanted, reward) in expected.Zip(actual))
        {
            Assert.AreEqual(wanted, reward, 1e-6);
        }
    }

    /// <summary>One game on a ready map, asked and completed as in a training.</summary>
    /// <param name="actions">Of the actors that learn, in the order in which they are asked.</param>
    /// <returns>The rewards of the decisions of every actor.</returns>
    private async Task<Dictionary<ActorId, List<float>>> PlayAsync(
        string world, TrainingSettings settings, int maxTurns, params ActorAction[] actions)
    {
        var sides = settings.Learns.GetSides();
        var calculations = sides.ToDictionary(side => side, side => TrainingReward.Create(side, settings, maxTurns));
        var game = new TrainingGame(
            new ScriptedDecisionService(),
            new TestModelInputs(),
            settings.GetInputVersion(),
            sides.ToDictionary(side => side, _ => new float[TestModelInputs.Size].AsMemory()),
            NullLogger<EpisodeRunner>.Instance);
        var setup = new EpisodeSetup
        {
            Seed = 1,
            InitialState = TextWorld.Parse(world),
            MaxTurns = maxTurns,
            ActorSpeed = settings.ActorSpeed,
            VisionRadius = Radius,
            ActorBrain = BrainKind.TrainedModel,
            Model = new Model(),
        };
        if (settings.HasEnemies)
        {
            setup = setup with
            {
                Enemies = new EnemySettings { Speed = settings.Enemies.Speed, VisionRadius = Radius, Brain = BrainKind.TrainedModel },
                EnemyModel = new Model(),
            };
        }

        var rewards = new Dictionary<ActorId, List<float>>();
        var end = await game.StartEpisodeAsync(setup, TestContext.CancellationToken);
        foreach (var action in actions)
        {
            Assert.IsNull(end, "The episode has ended too early.");
            end = await game.PlayStepAsync(action);
            foreach (var actor in end is null ? [game.Decider!] : game.Learners)
            {
                Complete(actor);
            }
        }

        Assert.IsNotNull(end, "The episode has not ended.");
        return rewards;

        void Complete(LearningActor actor)
        {
            if (actor.Open is not { } open)
            {
                return;
            }

            var reward = calculations[actor.Side].Calculate(actor.Id, open.Action, open.StepsLeftInTurn, open.HitWall, end);
            actor.Complete(reward);
            if (!rewards.TryGetValue(actor.Id, out var all))
            {
                rewards.Add(actor.Id, all = []);
            }

            all.Add(reward);
        }
    }

    private static async Task<(IReadOnlyList<TestTrainer.Message> Messages, IReadOnlyList<TrainingPointFigures> Points)> TrainAsync(
        decimal ofHero, decimal ofEnemies)
    {
        await using var host = new SeriesTestHost(decisions: new ScriptedDecisionService());
        await host.StartReadyWorkerAsync();
        host.Trainer.KeepsMessages = true;
        host.Trainer.Choose = turn => Wander(turn.Input.Span);
        var settings = TrainingDefaults.Get(LearningMode.BothAtOnce, 2);
        var id = await host.StartTrainingAsync(new StartTrainingCommand(
            settings with
            {
                BlockSharePercent = 0,
                WallPenalty = ofHero,
                EnemyRewards = settings.EnemyRewards! with { WallPenalty = ofEnemies },
            },
            5,
            [new TrainingStageSettings(10, 10, 100, 20, WithEnemies: true)]));
        await host.Store.UntilTrainingStateAsync(id, TrainingState.Completed);
        return (host.Trainer.Sessions.Single().Messages, await host.GetPointsAsync(id));
    }

    private static double GetSum(IReadOnlyList<TrainingPointFigures> points, ActorSide side) =>
        points.Sum(point => point.Sides.Single(item => item.Side == side).RewardSum);

    private static ActorAction Wander(ReadOnlySpan<float> input) =>
        (ActorAction)(1 + ((((int)input[0] * 7) + ((int)input[1] * 3) + (int)input[5]) % 9));

    private static bool IsOverTheEdge(ReadOnlySpan<float> input, ActorAction action)
    {
        var (x, y) = ((int)input[0], (int)input[1]);
        var isLeft = action is ActorAction.Left or ActorAction.UpLeft or ActorAction.DownLeft;
        var isRight = action is ActorAction.Right or ActorAction.UpRight or ActorAction.DownRight;
        var isUp = action is ActorAction.Up or ActorAction.UpLeft or ActorAction.UpRight;
        var isDown = action is ActorAction.Down or ActorAction.DownLeft or ActorAction.DownRight;
        return (isLeft && x == 0) || (isRight && x == 9) || (isDown && y == 0) || (isUp && y == 9);
    }

    private sealed class Model : ITrainedModel
    {
        public int VisionRadius => Radius;

        public void Dispose()
        {
        }
    }
}
