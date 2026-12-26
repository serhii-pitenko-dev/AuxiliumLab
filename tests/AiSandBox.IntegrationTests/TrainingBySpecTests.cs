using System.Net;
using System.Text.Json;
using AiSandBox.Api.Dtos;
using AiSandBox.Decision.Contracts;
using AiSandBox.Simulation.Contracts;
using Aisandbox.Training.V1;
using Microsoft.Extensions.DependencyInjection;

namespace AiSandBox.IntegrationTests;

/// <summary>
/// Spec 0014, AC-11, AC-13, AC-14 and AC-16 for every mode: whole trainings from the request to the messages of gRPC, with the
/// real database and the real brains. Every number that the trainer gets is compared with that of
/// <see cref="TrainingBySpec"/>. The actions are chosen by number of the message and game, so one that is given to another actor
/// changes everything that comes after it.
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

    /// <summary>The second stage has its episodes above 1,000, so that the first ones do not count for its result.</summary>
    [TestMethod]
    [DataRow("Chaser", 2, DisplayName = "Hero against 3 Chasers")]
    [DataRow("Random", -1, DisplayName = "Hero against 3 that play at random and see the whole map")]
    public Task HeroLearns(string brain, int enemyRadius) => CheckAsync(
        $$$"""
        {"learns":"Hero","blockSharePercent":15,"actorSpeed":2,"visionRadius":3,"seed":77,
         "enemies":{"count":3,"distance":4,"speed":1,"visionRadius":{{{enemyRadius}}},"brain":"{{{brain}}}"},
         "exitReward":2.5,"caughtPenalty":-3.25,"penalty":-0.75,"thresholdPercent":41,
         "stages":[{"width":10,"height":11,"episodes":150,"maxTurns":60,"withEnemies":false},
                   {"width":12,"height":10,"episodes":1200,"maxTurns":30,"withEnemies":true}]}
        """,
        hero: new(Radius, new(HeroAtExit: 2.5, HeroCaught: -3.25, Bonus: 0, Steps: -0.75)),
        learnerOfEnemies: null,
        new EnemiesDto { Count = 3, Distance = 4, Speed = 1, VisionRadius = enemyRadius, Brain = brain });

    [TestMethod]
    [DataRow("GoRight", 5, 3, DisplayName = "3 enemies against GoRight")]
    [DataRow("Random", -1, 1, DisplayName = "1 enemy against a hero that plays at random")]
    public Task EnemiesLearn(string brain, int heroRadius, int count) => CheckAsync(
        $$$"""
        {"learns":"Enemies","blockSharePercent":12,"actorSpeed":3,"visionRadius":{{{heroRadius}}},"brain":"{{{brain}}}","seed":77,
         "enemies":{"count":{{{count}}},"distance":2,"speed":2,"visionRadius":3},
         "enemyRewards":{"catchReward":1.5,"catchBonus":0.35,"exitPenalty":-2.5,"penalty":-0.45},"thresholdPercent":42,
         "stages":[{"width":10,"height":10,"episodes":150,"maxTurns":9},{"width":11,"height":12,"episodes":1200,"maxTurns":20}]}
        """,
        hero: null,
        learnerOfEnemies: new(Radius, new(HeroAtExit: -2.5, HeroCaught: 1.5, Bonus: 0.35, Steps: -0.45)),
        new EnemiesDto { Count = count, Distance = 2, Speed = 2, VisionRadius = Radius, Brain = null });

    /// <summary>
    /// Every value of the two sides is another one, also the radius, so the inputs have unequal sizes. The first stage has fewer
    /// decisions than a rollout, so its only learning is that of its end, and the phase of the hero goes on in the second one.
    /// </summary>
    [TestMethod]
    public Task BothLearnInTurns() => CheckAsync(
        """
        {"learns":"BothInTurns","learningsPerPhase":2,"blockSharePercent":13,"actorSpeed":2,"visionRadius":3,"seed":77,
         "enemies":{"count":2,"distance":3,"speed":3,"visionRadius":2},"exitReward":2.5,"caughtPenalty":-3.25,"penalty":-0.75,
         "enemyRewards":{"catchReward":1.5,"catchBonus":0.35,"exitPenalty":-2.25,"penalty":-0.45},
         "stages":[{"width":10,"height":11,"episodes":150,"maxTurns":25},{"width":12,"height":10,"episodes":1100,"maxTurns":30},
                   {"width":10,"height":10,"episodes":100,"maxTurns":7}]}
        """,
        hero: new(Radius, new(HeroAtExit: 2.5, HeroCaught: -3.25, Bonus: 0, Steps: -0.75)),
        learnerOfEnemies: new(Radius - 1, new(HeroAtExit: -2.25, HeroCaught: 1.5, Bonus: 0.35, Steps: -0.45)),
        new EnemiesDto { Count = 2, Distance = 3, Speed = 3, VisionRadius = Radius - 1, Brain = null },
        learningsPerPhase: 2);

    /// <summary>
    /// Here the hero has the greater speed, and again no two values are equal. Each side learns when it has enough itself: the
    /// enemies more often in the second stage. The last stage is too short for the hero, so there only the enemies learn.
    /// </summary>
    [TestMethod]
    public Task BothLearnAtOnce() => CheckAsync(
        """
        {"learns":"BothAtOnce","blockSharePercent":11,"actorSpeed":2,"visionRadius":2,"seed":77,
         "enemies":{"count":3,"distance":4,"speed":1,"visionRadius":3},"exitReward":1.75,"caughtPenalty":-2.5,"penalty":-0.65,
         "enemyRewards":{"catchReward":2.25,"catchBonus":0.4,"exitPenalty":-3.5,"penalty":-0.85},
         "stages":[{"width":10,"height":11,"episodes":120,"maxTurns":20},{"width":12,"height":10,"episodes":1100,"maxTurns":30},
                   {"width":10,"height":10,"episodes":100,"maxTurns":1}]}
        """,
        hero: new(Radius - 1, new(HeroAtExit: 1.75, HeroCaught: -2.5, Bonus: 0, Steps: -0.65)),
        learnerOfEnemies: new(Radius, new(HeroAtExit: -3.5, HeroCaught: 2.25, Bonus: 0.4, Steps: -0.85)),
        new EnemiesDto { Count = 3, Distance = 4, Speed = 1, VisionRadius = Radius, Brain = null });

    /// <param name="learningsPerPhase">0: one side learns, or both at the same time.</param>
    private async Task CheckAsync(
        string request, LearnerBySpec? hero, LearnerBySpec? learnerOfEnemies, EnemiesDto enemies, int learningsPerPhase = 0)
    {
        var isJoint = hero is not null && learnerOfEnemies is not null;
        var messages = new List<HostMessage>();
        var learningsOfTrainer = isJoint ? new LearningsBySpec(learningsPerPhase) : null;
        await using var trainer = await ScriptedTrainer.StartAsync(call =>
        {
            // A trainer that learns when it has to, but never changes. The model of a side is only its radius then.
            call.CountsLearnings = !isJoint;
            call.GetModel = isJoint ? side => [(byte)(side == Side.Hero ? hero : learnerOfEnemies)!.Radius] : null;
            return call.PlayAsync(Model, Choose, message =>
            {
                messages.Add(message);
                if (learningsOfTrainer is not null && message.StartTraining is null)
                {
                    learningsOfTrainer.Receive(message);
                    (call.Learnings[Side.Hero], call.Learnings[Side.Enemy]) = learningsOfTrainer.Learnings;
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
        foreach (var stage in training.Stages)
        {
            var maps = await ReadMapsAsync(scenario, training, stage, lastEpisode, lastEpisode + 3000);
            var expected = new TrainingBySpec(
                number => maps(number),
                number => played.TryGetValue(GetSeed(number), out var episode)
                    ? [.. episode.Decisions.Select(decision => new OpponentDecision(decision.ActorId.Value, decision.Action))]
                    : [],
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
                place = $"Stage {stage.Number}, step {number}";
                var (completed, following) = expected.Play(
                    deciders, [.. deciders.Select(decider => Choose(number, decider.Game))]);
                AssertCompleted(completed, step.Completed, place);
                AssertDeciders(following, step.Deciders, place);
                learnings?.Play(completed.Select(item => (item.Game, item.Actor)), following, step.FinishStage);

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
            lastEpisode = expected.LastEpisode;
        }

        Assert.HasCount(next, messages);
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
            ? value.GetDecimal().ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)
            : value.ToString();
    }

    private static void AssertCompleted(
        IReadOnlyList<ExpectedCompletion> expected, IReadOnlyList<Completed> actual, string place)
    {
        Assert.AreSequenceEqual(
            expected.Select(item => (item.Game, item.Actor, item.Ended)).Order(),
            actual.Select(item => (item.Game, item.Actor, item.Ended)).Order(),
            place);
        foreach (var item in actual)
        {
            Assert.AreEqual(
                expected.Single(other => (other.Game, other.Actor) == (item.Game, item.Actor)).Reward,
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
                    EnemyCount = stage.WithEnemies ? training.Enemies.Count : 0,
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
