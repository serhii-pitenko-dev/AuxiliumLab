using AiSandBox.Simulation.Contracts;
using AiSandBox.Simulation.Domain;
using Microsoft.Extensions.Logging;

namespace AiSandBox.Simulation.Application.Trainings;

/// <summary>
/// The games of one stage together: every game plays until it needs an action of the trainer, then all completed decisions and new
/// inputs go to the trainer in one message. The games are always asked in their order, so the numbers and maps of the episodes do
/// not depend on threads. All lists are used again for every message.
/// </summary>
internal sealed class TrainingGames : IAsyncDisposable
{
    private readonly EpisodeSetup setup;
    private readonly long trainingSeed;
    private readonly Dictionary<ActorSide, TrainingReward> rewards;
    private readonly StageOutcomes outcomes = new();
    private readonly PointRecorder recorder;
    private readonly CancellationTokenSource cancellation;
    private readonly TrainingGame[] games;
    private readonly List<CompletedDecision> completed = [];
    private readonly List<DecidingActor> deciders = [];

    /// <param name="settings">Of the training.</param>
    /// <param name="trainingSeed">Of the training.</param>
    /// <param name="stage">The one to play.</param>
    /// <param name="firstEpisode">The number of the first episode of this stage.</param>
    /// <param name="opponentModel">Null when the opponent plays without one. Not disposed here.</param>
    /// <param name="brains">For the side that does not learn.</param>
    /// <param name="modelInputs">For the sides that learn.</param>
    /// <param name="recorder">Gets every ended episode. This stage was started in it.</param>
    /// <param name="logger">Of the episodes.</param>
    /// <param name="cancellationToken">Ends all games.</param>
    public TrainingGames(
        TrainingSettings settings,
        long trainingSeed,
        TrainingStage stage,
        int firstEpisode,
        ITrainedModel? opponentModel,
        IDecisionService brains,
        IModelInputs modelInputs,
        PointRecorder recorder,
        ILogger<EpisodeRunner> logger,
        CancellationToken cancellationToken)
    {
        this.trainingSeed = trainingSeed;
        this.recorder = recorder;
        NextEpisode = firstEpisode;
        var sides = settings.Learns.GetSides();
        rewards = sides.ToDictionary(
            side => side, side => TrainingReward.Create(side, settings, stage.Settings.MaxTurns));
        setup = CreateSetup(settings, stage.Settings, opponentModel);

        var version = settings.GetInputVersion();
        games =
        [
            .. Enumerable.Range(0, stage.Games).Select(_ => new TrainingGame(
                brains,
                modelInputs,
                version,
                sides.ToDictionary(
                    side => side,
                    side => new float[modelInputs.GetSize(version, settings.GetVisionRadius(side))].AsMemory()),
                logger)),
        ];
        cancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
    }

    /// <summary>The number of the next episode that starts.</summary>
    public int NextEpisode { get; private set; }

    /// <summary>Of the ended episodes.</summary>
    public StageCounts Counts => outcomes.Counts;

    /// <summary>Starts all games and returns the actors that decide first. Called once.</summary>
    public async Task<IReadOnlyList<DecidingActor>> StartAsync() => (await PlayAsync([])).Deciders;

    /// <summary>
    /// Lets every game play until it needs an action again. Where an episode has ended the next one starts. When a whole episode
    /// has begun and ended without a decision, the game has no decider in this message and goes on in the next one: otherwise
    /// enemies that never act could keep it here for ever. The result is valid until the next call.
    /// </summary>
    /// <param name="actions">One for each decider of the call before, in their order.</param>
    public async ValueTask<TrainerStep> PlayAsync(IReadOnlyList<ActorAction> actions)
    {
        completed.Clear();
        deciders.Clear();
        var next = 0;
        for (var index = 0; index < games.Length; index++)
        {
            var game = games[index];
            if (game.Decider is not null
                && await game.PlayStepAsync(actions[next++]) is { } result)
            {
                End(index, result);
            }

            if (game.Decider is null && await StartEpisodeAsync(game) is { } withoutDecision)
            {
                End(index, withoutDecision);
            }

            if (game.Decider is { } decider)
            {
                Complete(index, decider, end: null);
                deciders.Add(new DecidingActor(index, decider.Id, decider.Side, decider.Input));
            }
        }

        return new TrainerStep(completed, deciders);
    }

    /// <summary>Drops the episodes that have not ended.</summary>
    public async ValueTask DisposeAsync()
    {
        await cancellation.CancelAsync();
        foreach (var game in games)
        {
            await game.WaitForEndAsync();
        }

        cancellation.Dispose();
    }

    private static EpisodeSetup CreateSetup(
        TrainingSettings settings, TrainingStageSettings stage, ITrainedModel? opponentModel)
    {
        var map = new MapSettings
        {
            Width = stage.Width,
            Height = stage.Height,
            BlockSharePercent = settings.BlockSharePercent,
        };
        var heroLearns = settings.Learns.Learns(ActorSide.Hero);
        var episode = new EpisodeSetup
        {
            Seed = 0,
            Map = map,
            MaxTurns = stage.MaxTurns,
            ActorSpeed = settings.ActorSpeed,
            VisionRadius = settings.VisionRadius,
            ActorBrain = heroLearns ? BrainKind.TrainedModel : settings.ActorBrain!.Value,
            Model = heroLearns ? new LearningModel(settings.VisionRadius) : opponentModel,
        };
        if (!stage.WithEnemies)
        {
            return episode;
        }

        var enemies = settings.Enemies;
        var enemiesLearn = settings.Learns.Learns(ActorSide.Enemy);
        return episode with
        {
            Map = map with { EnemyCount = settings.GetEnemyCount(stage), EnemyDistance = enemies.Distance },
            Enemies = new EnemySettings
            {
                Speed = enemies.Speed,
                VisionRadius = enemies.VisionRadius,
                Brain = enemiesLearn ? BrainKind.TrainedModel : enemies.Brain!.Value,
                ModelId = enemies.ModelId,
            },
            EnemyModel = enemiesLearn ? new LearningModel(enemies.VisionRadius) : opponentModel,
        };
    }

    /// <summary>
    /// The end of an episode completes the last decision of every actor that has one, and counts also when none has.
    /// </summary>
    private void End(int index, EpisodeResult result)
    {
        var learners = games[index].Learners;
        foreach (var learner in learners)
        {
            Complete(index, learner, result);
        }

        outcomes.Add(result);

        // The learners are all actors of their side that were placed in the episode, also those that have never decided. There is
        // one hero, so its average is its reward.
        recorder.AddEpisode(
            result,
            learners.GroupBy(learner => learner.Side)
                .ToDictionary(side => side.Key, side => side.Sum(learner => learner.Reward) / side.Count()));
    }

    /// <summary>Nothing when the actor has no open decision.</summary>
    private void Complete(int index, LearningActor actor, EpisodeResult? end)
    {
        if (actor.Open is not { } open)
        {
            return;
        }

        var reward = rewards[actor.Side].Calculate(actor.Id, open.Action, open.StepsLeftInTurn, end);
        completed.Add(new CompletedDecision(index, actor.Id, reward, Ended: end is not null));
        actor.Complete(reward);
    }

    private ValueTask<EpisodeResult?> StartEpisodeAsync(TrainingGame game)
    {
        var number = NextEpisode++;
        return game.StartEpisodeAsync(
            setup with { Seed = EpisodeSeed.DeriveForTraining(trainingSeed, number) }, cancellation.Token);
    }

    /// <summary>
    /// The model is in the trainer. Without this one the episode loop would refuse the brain, and with another brain its messages
    /// would be wrong.
    /// </summary>
    private sealed class LearningModel(int visionRadius) : ITrainedModel
    {
        public int VisionRadius => visionRadius;

        public void Dispose()
        {
        }
    }
}
