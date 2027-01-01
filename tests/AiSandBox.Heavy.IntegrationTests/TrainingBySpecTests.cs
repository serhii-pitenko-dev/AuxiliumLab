using System.Net;
using System.Text.Json;
using AiSandBox.Api.Dtos;
using AiSandBox.Decision.Contracts;
using AiSandBox.Simulation.Contracts;
using Aisandbox.Training.V1;
using Microsoft.Extensions.DependencyInjection;

namespace AiSandBox.Heavy.IntegrationTests;

/// <summary>
/// Spec 0014, AC-11, AC-13, AC-14 and AC-16 for every mode: whole trainings from the request to the messages of gRPC, with the
/// real database and the real brains. Every number that the trainer gets is compared with that of
/// <see cref="TrainingBySpec"/>. The actions are chosen by number of the message and game, so one that is given to another actor
/// changes everything that comes after it.
/// Spec 0019, AC-1 to AC-3 and AC-5: the points of these trainings, as the API reads them, are compared with those of
/// <see cref="PointsBySpec"/>. A side that learns alone does it often and at any message here, so that many learnings come too early
/// for a point; two sides learn as the real trainer does.
/// Spec 0021, AC-17 and AC-18: the collisions of these points and of the latest episodes of each stage. AC-25: Host sends exactly
/// what it sent before collisions were counted; the hashes come from commit 24bf1a2 with the same actions.
/// Spec 0023, AC-15: they are also those of a training in which a hit into a wall costs nothing.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class TrainingBySpecTests
{
    /// <summary>Requirement 6 of spec 0013, written a second time on purpose.</summary>
    private const long TrainingMark = 0x547261696E696E67;

    private const int Games = 8;
    private const long Seed = 77;

    /// <summary>Of the model that the trainer returns, so of a side that learns alone.</summary>
    private const int Radius = 3;

    private static readonly byte[] Model = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", "model-v2-r3.onnx"));

    private static PostgresServer server = null!;

    public required TestContext TestContext { get; init; }

    private CancellationToken Token => TestContext.CancellationToken;

    [ClassInitialize]
    public static async Task GetServer(TestContext context) =>
        server = await PostgresServer.GetSharedAsync(context.CancellationToken);

    /// <summary>The second stage has its episodes above 1,000, so that the first ones do not count for its result.</summary>
    [TestMethod]
    [DataRow("Chaser", 2, "eca768894d5ae6f3b53d019fd735b4ce", DisplayName = "Hero against 3 Chasers")]
    [DataRow("Random", -1, "7bc35b79dfbfc65bdc05310f7ef2c203", DisplayName = "Hero against 3 that play at random and see the whole map")]
    public Task HeroLearns(string brain, int enemyRadius, string hash) => CheckAsync(
        hash,
        $$$"""
        {"learns":"Hero","blockSharePercent":15,"actorSpeed":2,"visionRadius":3,"seed":77,
         "enemies":{"count":3,"distance":4,"speed":1,"visionRadius":{{{enemyRadius}}},"brain":"{{{brain}}}"},
         "exitReward":2.5,"caughtPenalty":-3.25,"penalty":-0.75,"thresholdPercent":41,
         "stages":[{"width":10,"height":11,"episodes":150,"maxTurns":60,"withEnemies":false},
                   {"width":12,"height":10,"episodes":1200,"maxTurns":30,"withEnemies":true}]}
        """,
        hero: new(Radius, new(HeroAtExit: 2.5, HeroCaught: -3.25, Bonus: 0, Steps: -0.75)),
        learnerOfEnemies: null,
        new EnemiesDto { Way = "FixedNumber", Value = null, Count = 3, Distance = 4, Speed = 1, VisionRadius = enemyRadius, Brain = brain });

    [TestMethod]
    [DataRow("GoRight", 5, 3, "51401d32ea0acbe2cea63a24adf55033", DisplayName = "3 enemies against GoRight")]
    [DataRow("Random", -1, 1, "b43755cb4a7b57fe001e0aa4b4a21cf9", DisplayName = "1 enemy against a hero that plays at random")]
    [DataRow("Random", 1, 3, "4abe142f5385f3297a9be7a5b8587d4e", DisplayName = "3 enemies against a hero that plays at random and does not see a diagonal cell")]
    public Task EnemiesLearn(string brain, int heroRadius, int count, string hash) => CheckAsync(
        hash,
        $$$"""
        {"learns":"Enemies","blockSharePercent":12,"actorSpeed":3,"visionRadius":{{{heroRadius}}},"brain":"{{{brain}}}","seed":77,
         "enemies":{"count":{{{count}}},"distance":2,"speed":2,"visionRadius":3},
         "enemyRewards":{"catchReward":1.5,"catchBonus":0.35,"exitPenalty":-2.5,"penalty":-0.45},"thresholdPercent":42,
         "stages":[{"width":10,"height":10,"episodes":150,"maxTurns":9},{"width":11,"height":12,"episodes":1200,"maxTurns":20}]}
        """,
        hero: null,
        learnerOfEnemies: new(Radius, new(HeroAtExit: -2.5, HeroCaught: 1.5, Bonus: 0.35, Steps: -0.45)),
        new EnemiesDto { Way = "FixedNumber", Value = null, Count = count, Distance = 2, Speed = 2, VisionRadius = Radius, Brain = null });

    /// <summary>
    /// Spec 0019, AC-2: a hero in the middle of a narrow map leaves few cells that are far enough away, so there are episodes with
    /// every number of enemies from 0 to 3. The one that catches earns 1, the others 0.1.
    /// </summary>
    [TestMethod]
    public Task EnemiesThatFindNoPlaceAreNotInTheAverage() => CheckAsync(
        "b76eae0fa9b46dbce455a5c8bbd954c8",
        """
        {"learns":"Enemies","blockSharePercent":40,"actorSpeed":2,"visionRadius":5,"brain":"Random","seed":77,
         "enemies":{"count":3,"distance":9,"speed":4,"visionRadius":3},
         "enemyRewards":{"catchReward":0.1,"catchBonus":0.9,"exitPenalty":-1,"penalty":0},"thresholdPercent":42,
         "stages":[{"width":10,"height":10,"episodes":1200,"maxTurns":30}]}
        """,
        hero: null,
        learnerOfEnemies: new(Radius, new(HeroAtExit: -1, HeroCaught: 0.1, Bonus: 0.9, Steps: 0)),
        new EnemiesDto { Way = "FixedNumber", Value = null, Count = 3, Distance = 9, Speed = 4, VisionRadius = Radius, Brain = null },
        placed: [0, 1, 2, 3]);

    /// <summary>
    /// Every value of the two sides is another one, also the radius, so the inputs have unequal sizes. The first stage has fewer
    /// decisions than a rollout, so its only learning is that of its end, and the phase of the hero goes on in the second one.
    /// </summary>
    [TestMethod]
    public Task BothLearnInTurns() => CheckAsync(
        "858531ff49344c7c39adb2547a778312",
        """
        {"learns":"BothInTurns","learningsPerPhase":2,"blockSharePercent":13,"actorSpeed":2,"visionRadius":3,"seed":77,
         "enemies":{"count":2,"distance":3,"speed":3,"visionRadius":2},"exitReward":2.5,"caughtPenalty":-3.25,"penalty":-0.75,
         "enemyRewards":{"catchReward":1.5,"catchBonus":0.35,"exitPenalty":-2.25,"penalty":-0.45},
         "stages":[{"width":10,"height":11,"episodes":150,"maxTurns":25},{"width":12,"height":10,"episodes":1100,"maxTurns":30},
                   {"width":10,"height":10,"episodes":100,"maxTurns":7}]}
        """,
        hero: new(Radius, new(HeroAtExit: 2.5, HeroCaught: -3.25, Bonus: 0, Steps: -0.75)),
        learnerOfEnemies: new(Radius - 1, new(HeroAtExit: -2.25, HeroCaught: 1.5, Bonus: 0.35, Steps: -0.45)),
        new EnemiesDto { Way = "FixedNumber", Value = null, Count = 2, Distance = 3, Speed = 3, VisionRadius = Radius - 1, Brain = null },
        learningsPerPhase: 2);

    /// <summary>
    /// Here the hero has the greater speed, and again no two values are equal. Each side learns when it has enough itself: the
    /// enemies more often in the second stage. The last stage is too short for the hero, so there only the enemies learn.
    /// </summary>
    [TestMethod]
    public Task BothLearnAtOnce() => CheckAsync(
        "c058d429ce51891d4046024bb603a657",
        """
        {"learns":"BothAtOnce","blockSharePercent":11,"actorSpeed":2,"visionRadius":2,"seed":77,
         "enemies":{"count":3,"distance":4,"speed":1,"visionRadius":3},"exitReward":1.75,"caughtPenalty":-2.5,"penalty":-0.65,
         "enemyRewards":{"catchReward":2.25,"catchBonus":0.4,"exitPenalty":-3.5,"penalty":-0.85},
         "stages":[{"width":10,"height":11,"episodes":120,"maxTurns":20},{"width":12,"height":10,"episodes":1100,"maxTurns":30},
                   {"width":10,"height":10,"episodes":100,"maxTurns":1}]}
        """,
        hero: new(Radius - 1, new(HeroAtExit: 1.75, HeroCaught: -2.5, Bonus: 0, Steps: -0.65)),
        learnerOfEnemies: new(Radius, new(HeroAtExit: -3.5, HeroCaught: 2.25, Bonus: 0.4, Steps: -0.85)),
        new EnemiesDto { Way = "FixedNumber", Value = null, Count = 3, Distance = 4, Speed = 1, VisionRadius = Radius, Brain = null });

    /// <summary>
    /// Spec 0023, AC-16, AC-18 and AC-19: both sides with a price of their own for each hit into a wall. Every received reward is the
    /// calculated one, rounded once to the 32-bit number of the message, and the inputs are those without a price.
    /// </summary>
    [TestMethod]
    public Task PricesOfAHitReachTheDecisionsOfTheRightSide() => CheckAsync(
        null,
        """
        {"learns":"BothAtOnce","blockSharePercent":11,"actorSpeed":2,"visionRadius":2,"seed":77,
         "enemies":{"count":3,"distance":4,"speed":1,"visionRadius":3},"exitReward":1.75,"caughtPenalty":-2.5,"penalty":-0.65,
         "wallPenalty":-0.0001,
         "enemyRewards":{"catchReward":2.25,"catchBonus":0.4,"exitPenalty":-3.5,"penalty":-0.85,"wallPenalty":-0.005},
         "stages":[{"width":10,"height":11,"episodes":120,"maxTurns":20},{"width":12,"height":10,"episodes":1100,"maxTurns":30},
                   {"width":10,"height":10,"episodes":100,"maxTurns":1}]}
        """,
        hero: new(Radius - 1, new(HeroAtExit: 1.75, HeroCaught: -2.5, Bonus: 0, Steps: -0.65, Wall: -0.0001)),
        learnerOfEnemies: new(Radius, new(HeroAtExit: -3.5, HeroCaught: 2.25, Bonus: 0.4, Steps: -0.85, Wall: -0.005)),
        new EnemiesDto { Way = "FixedNumber", Value = null, Count = 3, Distance = 4, Speed = 1, VisionRadius = Radius, Brain = null });

    /// <summary>The same for a hero that learns alone, with the highest price.</summary>
    [TestMethod]
    public Task HighestPriceReachesAHeroThatLearnsAlone() => CheckAsync(
        null,
        """
        {"learns":"Hero","blockSharePercent":15,"actorSpeed":2,"visionRadius":3,"seed":77,
         "enemies":{"count":3,"distance":4,"speed":1,"visionRadius":2,"brain":"Chaser"},
         "exitReward":2.5,"caughtPenalty":-3.25,"penalty":-0.75,"wallPenalty":-1,"thresholdPercent":41,
         "stages":[{"width":10,"height":11,"episodes":150,"maxTurns":60,"withEnemies":false},
                   {"width":12,"height":10,"episodes":1200,"maxTurns":30,"withEnemies":true}]}
        """,
        hero: new(Radius, new(HeroAtExit: 2.5, HeroCaught: -3.25, Bonus: 0, Steps: -0.75, Wall: -1)),
        learnerOfEnemies: null,
        new EnemiesDto { Way = "FixedNumber", Value = null, Count = 3, Distance = 4, Speed = 1, VisionRadius = 2, Brain = "Chaser" });

    /// <param name="hash">Of all messages to the trainer. Null: with a price of a hit, and then every reward is compared exactly.</param>
    /// <param name="learningsPerPhase">0: one side learns, or both at the same time.</param>
    /// <param name="placed">The numbers of enemies that have to occur in an episode in which one of them has caught, and 0.</param>
    private async Task CheckAsync(
        string? hash,
        string request,
        LearnerBySpec? hero,
        LearnerBySpec? learnerOfEnemies,
        EnemiesDto enemies,
        int learningsPerPhase = 0,
        int[]? placed = null)
    {
        var isJoint = hero is not null && learnerOfEnemies is not null;
        var messages = new List<HostMessage>();
        var learningsOfTrainer = isJoint ? new LearningsBySpec(learningsPerPhase) : null;
        var single = hero is null ? Side.Enemy : Side.Hero;
        var (stageOfTrainer, numberOfTrainer) = (0, 0);
        IReadOnlyList<(bool IsHero, int Decisions)> learnedByTrainer = [];
        await using var trainer = await ScriptedTrainer.StartAsync(call =>
        {
            // A trainer that learns when it has to, but never changes. The model of a side is only its radius then.
            call.CountsLearnings = false;
            call.GetLearned = side => ToMessage(CreateLearning(
                learnedByTrainer.Single(item => item.IsHero == (side == Side.Hero)), call.Learnings[side]));
            call.GetModel = isJoint ? side => [(byte)(side == Side.Hero ? hero : learnerOfEnemies)!.Radius] : null;
            return call.PlayAsync(Model, Choose, message =>
            {
                messages.Add(message);
                (stageOfTrainer, numberOfTrainer) = message.StartStage is null
                    ? (stageOfTrainer, numberOfTrainer + 1) : (stageOfTrainer + 1, -1);
                if (learningsOfTrainer is not null && message.StartTraining is null)
                {
                    learningsOfTrainer.Receive(message);
                    learnedByTrainer = learningsOfTrainer.Latest;
                    (call.Learnings[Side.Hero], call.Learnings[Side.Enemy]) = learningsOfTrainer.Learnings;
                }
                else if (message.Step is { } step)
                {
                    learnedByTrainer = GetLearningOfOneSide(hero is not null, stageOfTrainer, numberOfTrainer, step.FinishStage);
                    call.Learnings[single] += learnedByTrainer.Count;
                }

                return Task.FromResult(false);
            });
        });
        var brains = new RecordedBrains();
        await using var scenario = await SeriesScenario.StartAsync(
            server,
            Token,
            new() { ["Trainer:Address"] = trainer.Address },
            configure: services =>
            {
                brains.Register(services);
                if (isJoint)
                {
                    services.AddSingleton<IModelEvaluatorFactory>(new RadiusFactory());
                }
            });
        scenario.Brain.Know(Seed ^ TrainingMark, 5000);
        var (status, text, _) = await scenario.PostAsync("/trainings", JsonElement.Parse(request));
        Assert.AreEqual(HttpStatusCode.Created, status, text);
        var id = JsonElement.Parse(text).GetProperty("id").GetInt64();
        TrainingDto training = null!;
        await SeriesHost.WaitUntilAsync(
            async () =>
            {
                training = await scenario.ReadAsync<TrainingDto>($"/trainings/{id}");
                return (training.Ended is not null, $"Last seen: {training}");
            },
            Token);
        Assert.AreEqual("Completed", training.State);
        AssertHasSettings(JsonElement.Parse(request), training, enemies);

        var played = brains.Episodes.ToDictionary();
        var start = messages[0].StartTraining;
        Assert.AreEqual((Seed, 2, learningsPerPhase), (start.Seed, start.InputVersion, start.LearningsPerPhase));
        var sides = new List<(Side, int)>();
        if (hero is not null)
        {
            sides.Add((Side.Hero, GetInputSize(hero.Radius)));
        }

        if (learnerOfEnemies is not null)
        {
            sides.Add((Side.Enemy, GetInputSize(learnerOfEnemies.Radius)));
        }

        Assert.AreSequenceEqual(sides, start.Sides.Select(side => (side.Side, side.InputSize)));
        var learnings = isJoint ? new LearningsBySpec(learningsPerPhase) : null;
        var next = 1;
        var lastEpisode = 0;
        var points = new PointsBySpec(hero is not null, learnerOfEnemies is not null);
        var learningsOfSide = new Dictionary<bool, int> { [true] = 0, [false] = 0 };
        var isPhaseCutInAnEpisode = false;
        var isWithoutDecision = false;
        var all = new List<EpisodeBySpec>();
        var results = new HashSet<(bool IsHero, MoveBySpec Result)>();
        foreach (var stage in training.Stages)
        {
            points.StartStage(stage.Number, stage.EpisodesToPlay);
            var maps = await ReadMapsAsync(scenario, training, stage, lastEpisode, lastEpisode + 3000);
            var expected = new TrainingBySpec(
                number => maps(number),
                number => played.TryGetValue(GetSeed(number), out var episode)
                    ? [.. episode.Decisions.Select(decision => new OpponentDecision(decision.ActorId.Value, decision.Action))]
                    : [],
                training.VisionRadius,
                hero,
                learnerOfEnemies,
                seesEnemies: true,
                training.ActorSpeed,
                training.Enemies.Speed,
                stage.MaxTurns);
            var startStage = messages[next++].StartStage;
            Assert.AreEqual(
                (Games, 8192, 256), (startStage.Games, startStage.RolloutDecisions, startStage.MinLastDecisions));
            var deciders = expected.Start(Games, lastEpisode);
            var place = $"Stage {stage.Number}, start";
            AssertDeciders(deciders, startStage.Deciders, place);
            learnings?.StartStage(deciders);
            for (var number = 0; ; number++)
            {
                var step = messages[next++].Step;
                var endedBefore = expected.Outcomes.Count;
                var phaseBefore = learnings?.Phase;
                place = $"Stage {stage.Number}, step {number}";
                var (completed, following) = expected.Play(
                    deciders, [.. deciders.Select(decider => Choose(number, decider.Game))]);
                AssertCompleted(completed, step.Completed, place, isExact: hash is null);
                AssertDeciders(following, step.Deciders, place);
                learnings?.Play(completed.Select(item => (item.Game, item.Actor)), following, step.FinishStage);
                var latest = learnings?.Latest ?? GetLearningOfOneSide(hero is not null, stage.Number, number, step.FinishStage);
                var isCut = points.Play(
                    expected.Outcomes.Skip(endedBefore),
                    [.. latest.Select(item => CreateLearning(item, ++learningsOfSide[item.IsHero]))],
                    step.FinishStage);
                isPhaseCutInAnEpisode |= isCut && !step.FinishStage && learnings?.Phase != phaseBefore && expected.HasEarned.Contains(true);

                // Not later and not earlier: with the message in which the number is reached.
                Assert.AreEqual(expected.Outcomes.Count >= stage.EpisodesToPlay, step.FinishStage, place);
                if (step.FinishStage)
                {
                    break;
                }

                deciders = following;
            }

            AssertResult(expected, stage, training.ThresholdPercent);
            Assert.AreEqual(isJoint, stage.State == "Finished", stage.State);
            AssertOpponent(training, stage, lastEpisode, expected.LastEpisode, played);
            isWithoutDecision |= expected.Outcomes.TakeLast(1000).Any(episode => episode is { Enemies: 0, HeroSteps: > 0 });
            lastEpisode = expected.LastEpisode;
            all.AddRange(expected.Outcomes);
            results.UnionWith(expected.Results);
        }

        Assert.HasCount(next, messages);
        if (hash is not null)
        {
            Assert.AreEqual(hash, MessagesHash.Calculate(messages));
        }
        else
        {
            // Otherwise the test would say nothing of hits, and of blocked steps that are none.
            Assert.AreSequenceEqual(
                hero is null ? [] : [MoveBySpec.Free, MoveBySpec.HitWall],
                results.Where(item => item.IsHero).Select(item => item.Result).Order());
            Assert.AreSequenceEqual(
                learnerOfEnemies is null ? [] : Enum.GetValues<MoveBySpec>(),
                results.Where(item => !item.IsHero).Select(item => item.Result).Order());
        }

        Assert.AreEqual(training.VisionRadius == 1, all.Exists(episode => episode.WalkedIntoUnseen));
        await AssertPointsAsync(scenario, training, points);
        Assert.AreEqual(learningsPerPhase > 0, isPhaseCutInAnEpisode, "An episode goes on over a point at which the sides change.");
        if (placed is not null)
        {
            Assert.IsTrue(isWithoutDecision, "AC-18: an episode in which nobody who learns has decided is among the latest.");
            Assert.AreSequenceEqual(placed, all.Select(episode => episode.Enemies).Distinct().Order());
            Assert.AreSequenceEqual(
                placed.Where(count => count > 0),
                all.Where(episode => episode.Outcome == EpisodeOutcome.Caught).Select(episode => episode.Enemies).Distinct().Order());
        }

        if (learnings is not null)
        {
            TestContext.WriteLine($"Learnings: {string.Join(", ", learnings.Log)}");
            if (learningsPerPhase > 0)
            {
                Assert.IsGreaterThanOrEqualTo(3, learnings.Phase, "The sides have changed three times.");
            }
            else
            {
                AssertRhythms(learnings);
            }

            await AssertSidesAsync(scenario, training, learnings, [(byte)hero!.Radius, (byte)learnerOfEnemies!.Radius]);
        }
    }

    /// <summary>Of a side that learns alone. At the end of a stage only in the odd ones.</summary>
    private static IReadOnlyList<(bool IsHero, int Decisions)> GetLearningOfOneSide(bool isHero, int stage, int number, bool isLast) =>
        (isLast ? stage % 2 == 1 : number % 23 == 5) ? [(isHero, 100 + (number * 37 % 300))] : [];

    /// <summary>Some values are missing, 0 or far below it, and no two learnings of the sides are alike.</summary>
    /// <param name="count">All learnings of this side until now.</param>
    private static LearningBySpec CreateLearning((bool IsHero, int Decisions) learning, int count) => new(
        learning.IsHero,
        learning.Decisions,
        Randomness: count % 5 == 4 ? null : count == 1 ? 0 : (learning.IsHero ? 0.9 : 0.4) - (count / 10_000.0),
        Prediction: ((count + (learning.IsHero ? 0 : 1)) % 4) switch
        {
            0 => null,
            1 => -3,
            2 => 0,
            _ => (learning.IsHero ? 0.75 : 0.25) + (count / 10_000.0),
        });

    private static Learned ToMessage(LearningBySpec learning)
    {
        var message = new Learned { Decisions = learning.Decisions };
        if (learning.Randomness is { } randomness)
        {
            message.Randomness = randomness;
        }

        if (learning.Prediction is { } prediction)
        {
            message.Prediction = prediction;
        }

        return message;
    }

    /// <summary>All of them, the rest after one that is known, and their number in the list.</summary>
    private async Task AssertPointsAsync(SeriesScenario scenario, TrainingDto training, PointsBySpec expected)
    {
        var points = await scenario.ReadAsync<TrainingPointDto[]>($"/trainings/{training.Id}/points");
        TestContext.WriteLine($"{points.Length} points, {expected.Postponed} learnings came too early for one");
        PointsBySpec.AssertEqual(expected.Points, points);
        Assert.IsLessThanOrEqualTo((training.RunningSeconds + 1) * 1000, points[^1].RunningMilliseconds);
        Assert.AreEqual(training.Stages.Sum(stage => stage.Episodes), points[^1].TotalEpisodes);
        Assert.AreEqual(training.Stages.Count, points.Select(point => point.Stage).Distinct().Count());
        if (training.Sides.Count == 1)
        {
            Assert.IsGreaterThan(10, expected.Postponed);
            Assert.IsGreaterThan(20, points.Length);
        }

        var after = points.Length / 2;
        Assert.AreSequenceEqual(
            points.Skip(after).Select(point => point.Number),
            (await scenario.ReadAsync<TrainingPointDto[]>($"/trainings/{training.Id}/points?after={after}")).Select(point => point.Number));
        Assert.AreEqual(
            points.Length, (await scenario.ReadAsync<PagedListDto<TrainingSummaryDto>>("/trainings")).Items.Single().Points);
    }

    private static int GetInputSize(int radius) => (7 * ((2 * radius) + 1) * ((2 * radius) + 1)) + 6;

    /// <summary>Otherwise the test would say nothing of these cases.</summary>
    private static void AssertRhythms(LearningsBySpec learnings)
    {
        var second = learnings.Log.IndexOf("stage", 1);
        var last = learnings.Log.LastIndexOf("stage");
        Assert.AreEqual(2, second, "The first stage has only the learning at its end.");
        Assert.Contains(" + ", learnings.Log[1], "It is one of both sides.");
        var sides = learnings.Log[second..last].Where(entry => !entry.Contains('+')).Select(entry => entry.Split(' ')[0]).ToHashSet();
        Assert.IsTrue(sides.IsSupersetOf(["hero", "enemies"]), "In the second stage each side also learns without the other.");
        Assert.HasCount(last + 2, learnings.Log);
        Assert.StartsWith("enemies ", learnings.Log[^1]);
    }

    /// <summary>How often each side has learned, and that each has the model of its own.</summary>
    private static async Task AssertSidesAsync(SeriesScenario scenario, TrainingDto training, LearningsBySpec learnings, byte[] models)
    {
        Assert.AreSequenceEqual(
            [
                new TrainingSideDto(ActorSides.Hero, learnings.Learnings.Hero, HasUsableModel: true, SeesEnemies: true),
                new TrainingSideDto(ActorSides.Enemy, learnings.Learnings.Enemies, HasUsableModel: true, SeesEnemies: true),
            ],
            training.Sides);
        Assert.AreEqual((null, null, null), (training.ThresholdPercent, training.Brain, training.ModelId));
        Assert.AreSequenceEqual(
            [$"1 3 2 {models[0]:x2}", $"2 3 2 {models[1]:x2}"],
            await scenario.QueryAsync(
                "SELECT concat_ws(' ', side, stage, input_version, encode(onnx, 'hex')) FROM simulation.trained_models ORDER BY side"));
        Assert.AreSequenceEqual(
            [(ActorSides.Hero, (int)models[0]), (ActorSides.Enemy, models[1])],
            (await scenario.ReadAsync<ModelDto[]>("/models")).OrderByDescending(model => model.Side)
                .Select(model => (model.Side, model.VisionRadius)));
    }

    private static int Choose(int message, int game)
    {
        unchecked
        {
            var mixed = ((uint)message * 2654435761) ^ ((uint)game * 1566083941);
            return 1 + (int)((mixed >> 13) % 9);
        }
    }

    private static long GetSeed(int number) => new EpisodeKey(Seed ^ TrainingMark, number).Seed;

    /// <summary>The settings of the request, as the page of the training gets them from the database.</summary>
    private static void AssertHasSettings(JsonElement request, TrainingDto training, EnemiesDto enemies)
    {
        var answer = JsonSerializer.SerializeToElement(training, JsonSerializerOptions.Web);
        foreach (var setting in request.EnumerateObject().Where(item => item.Name is not ("enemies" or "stages" or "enemyRewards")))
        {
            Assert.AreEqual(setting.Value.ToString(), Normalize(answer.GetProperty(setting.Name)), setting.Name);
        }

        Assert.AreEqual(enemies, training.Enemies);
        if (request.TryGetProperty("enemyRewards", out var rewards))
        {
            foreach (var reward in rewards.EnumerateObject())
            {
                Assert.AreEqual(
                    reward.Value.ToString(), Normalize(answer.GetProperty("enemyRewards").GetProperty(reward.Name)), reward.Name);
            }
        }

        foreach (var (stage, saved) in request.GetProperty("stages").EnumerateArray().Zip(training.Stages))
        {
            Assert.AreEqual(
                (stage.GetProperty("width").GetInt32(), stage.GetProperty("height").GetInt32(),
                    stage.GetProperty("episodes").GetInt32(), stage.GetProperty("maxTurns").GetInt32(),
                    !stage.TryGetProperty("withEnemies", out var mark) || mark.GetBoolean()),
                (saved.Width, saved.Height, saved.EpisodesToPlay, saved.MaxTurns, saved.WithEnemies));
        }

        // 2.50 of the database is 2.5 of the request.
        static string Normalize(JsonElement value) => value.ValueKind == JsonValueKind.Number
            ? value.GetDecimal().ToString("0.####", System.Globalization.CultureInfo.InvariantCulture)
            : value.ToString();
    }

    private static void AssertCompleted(
        IReadOnlyList<ExpectedCompletion> expected, IReadOnlyList<Completed> actual, string place, bool isExact)
    {
        Assert.AreSequenceEqual(
            expected.Select(item => (item.Game, item.Actor, item.Ended)).Order(),
            actual.Select(item => (item.Game, item.Actor, item.Ended)).Order(),
            place);
        foreach (var item in actual)
        {
            var reward = expected.Single(other => (other.Game, other.Actor) == (item.Game, item.Actor)).Reward;
            if (isExact)
            {
                Assert.AreEqual((float)reward, item.Reward, $"{place}, actor {item.Actor} of game {item.Game}");
                continue;
            }

            Assert.AreEqual(
                reward,
                item.Reward,
                0.00001,
                $"{place}, actor {item.Actor} of game {item.Game}");
        }
    }

    private static void AssertDeciders(
        IReadOnlyList<ExpectedDecider> expected, IReadOnlyList<Decider> actual, string place)
    {
        Assert.AreSequenceEqual(
            expected.Select(item => (item.Game, item.Actor)), actual.Select(item => (item.Game, item.Actor)), place);
        foreach (var (item, other) in expected.Zip(actual))
        {
            Assert.AreEqual(item.IsHero ? Side.Hero : Side.Enemy, other.Side, place);
            Assert.HasCount(item.Input.Length, other.Input, place);
            for (var index = 0; index < item.Input.Length; index++)
            {
                Assert.AreEqual(item.Input[index], other.Input[index], 0.000001f, $"{place}, game {item.Game}, number {index}");
            }
        }
    }

    private void AssertResult(TrainingBySpec expected, TrainingStageDto stage, int? threshold)
    {
        var latest = expected.Outcomes.TakeLast(1000).ToList();
        TestContext.WriteLine(
            $"Stage {stage.Number}: {expected.Outcomes.Count} episodes, {expected.WithoutDecision} without a decision, latest: "
            + string.Join(", ", latest.GroupBy(episode => episode.Outcome).Select(group => $"{group.Key} {group.Count()}")));
        Assert.AreEqual((long)expected.Outcomes.Count, stage.Episodes);
        Assert.AreEqual((8, null), (stage.Games, stage.StepsPerGame));
        Assert.AreEqual(GetRate(EpisodeOutcome.ExitReached), stage.FoundExitRate!.Value, 1e-9);
        Assert.AreEqual(GetRate(EpisodeOutcome.Caught), stage.CaughtRate!.Value, 1e-9);
        Assert.AreEqual(GetRate(EpisodeOutcome.TurnLimitReached), stage.TurnLimitRate!.Value, 1e-9);
        Assert.AreEqual(stage.WithEnemies ? threshold : 80, stage.ThresholdPercent);
        if (stage.WithEnemies && stage.Number == 2)
        {
            // Otherwise the test would say nothing of these ends.
            foreach (var outcome in Enum.GetValues<EpisodeOutcome>())
            {
                Assert.IsGreaterThan(0, latest.Count(episode => episode.Outcome == outcome), $"{outcome}");
            }
        }

        // Spec 0021, AC-18.
        var sums = PointsBySpec.Sum(latest);
        Assert.AreEqual(expected.Outcomes.Count <= 1000, sums == PointsBySpec.Sum(expected.Outcomes), "The first ones had collisions too.");
        var caught = latest.Count(episode => episode.Outcome == EpisodeOutcome.Caught);
        Assert.AreEqual(new CountedShareDto(sums.BlockedSteps, latest.Sum(episode => episode.HeroSteps)), stage.BlockedSteps);
        Assert.AreEqual(new CountedShareDto(sums.WalkedIntoEnemy, caught), stage.WalkedIntoEnemy);
        Assert.AreEqual(new CountedShareDto(sums.EnemyStepsBlockedByEnemy, sums.EnemySteps), stage.EnemiesInEachOthersWay);

        double GetRate(EpisodeOutcome outcome) => latest.Count(episode => episode.Outcome == outcome) / (double)latest.Count;
    }

    /// <summary>
    /// Host asks its brains only for the side that does not learn, and with the settings of this side. When both learn, for nobody.
    /// </summary>
    private static void AssertOpponent(
        TrainingDto training, TrainingStageDto stage, int before, int last, Dictionary<long, RecordedBrains.Recorded> played)
    {
        for (var number = before + 1; number <= last; number++)
        {
            var hasEpisode = played.TryGetValue(GetSeed(number), out var episode);
            Assert.AreEqual(stage.WithEnemies && training.Sides.Count == 1, hasEpisode, $"Episode {number}");
            foreach (var actor in episode?.Setup.Actors ?? [])
            {
                Assert.AreEqual(
                    training.Learns == "Enemies"
                        ? (ActorSide.Hero, training.Brain, training.ActorSpeed, training.VisionRadius)
                        : (ActorSide.Enemy, training.Enemies.Brain, training.Enemies.Speed, training.Enemies.VisionRadius),
                    (actor.Side, actor.Brain.ToString(), actor.Speed, actor.VisionRadius));
            }
        }
    }

    /// <summary>The maps of a stage as the engine makes them for every episode that is played with these settings.</summary>
    private async Task<Func<int, WorldState>> ReadMapsAsync(
        SeriesScenario scenario, TrainingDto training, TrainingStageDto stage, int before, int last)
    {
        var runner = scenario.Host.Services.GetRequiredService<IEpisodeRunner>();
        var maps = new Dictionary<int, WorldState>();
        for (var number = before + 1; number <= last; number++)
        {
            var listener = new MapListener();
            var setup = new EpisodeSetup
            {
                Seed = GetSeed(number),
                Map = new MapSettings
                {
                    Width = stage.Width,
                    Height = stage.Height,
                    BlockSharePercent = training.BlockSharePercent,
                    EnemyCount = stage.EnemyCount,
                    EnemyDistance = training.Enemies.Distance!.Value,
                },
            };
            await Assert.ThrowsExactlyAsync<EnoughException>(() => runner.RunAsync(setup, listener, Token));
            maps.Add(number, listener.Map!);
        }

        return number => maps[number];
    }

    /// <summary>The file of a model is one byte here: its radius. One with the radius of the other side has a wrong size.</summary>
    private sealed class RadiusFactory : IModelEvaluatorFactory
    {
        public IModelEvaluator Load(byte[] onnx) => new Evaluator(GetInputSize(onnx.Single()));

        private sealed class Evaluator(int inputSize) : IModelEvaluator
        {
            public int InputSize => inputSize;

            public void Evaluate(ReadOnlySpan<float> input, Span<float> logits) => logits.Clear();

            public void Dispose()
            {
            }
        }
    }

    private sealed class EnoughException : Exception;

    private sealed class MapListener : IEpisodeListener
    {
        public WorldState? Map { get; private set; }

        public ValueTask OnStartedAsync(WorldState initialState)
        {
            Map = initialState;
            throw new EnoughException();
        }

        public ValueTask OnStepAsync(EpisodeStep episodeStep) => ValueTask.CompletedTask;
    }
}
