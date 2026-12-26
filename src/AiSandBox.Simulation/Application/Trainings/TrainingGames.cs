using AiSandBox.Simulation.Contracts;
using AiSandBox.Simulation.Domain;
using Microsoft.Extensions.Logging;

namespace AiSandBox.Simulation.Application.Trainings;

/// <summary>
/// The games of one stage in step: every game plays one step, then all completed decisions and new inputs go to the trainer
/// together. The games are always asked in their order, so the numbers and maps of the episodes do not depend on threads. All
/// arrays are used again for every step.
/// </summary>
internal sealed class TrainingGames : IAsyncDisposable
{
    private readonly EpisodeSetup setup;
    private readonly long trainingSeed;
    private readonly TrainingReward reward;
    private readonly StageOutcomes outcomes = new();
    private readonly CancellationTokenSource cancellation;
    private readonly TrainingGame[] games;
    private readonly float[][] inputs;
    private readonly CompletedDecision[] completed;
    private readonly DecidingActor[] deciders;

    /// <param name="firstEpisode">The number of the first episode of this stage.</param>
    /// <param name="cancellationToken">Ends all games.</param>
    public TrainingGames(
        TrainingSettings settings,
        long trainingSeed,
        TrainingStage stage,
        int firstEpisode,
        IModelInputs modelInputs,
        ILogger<EpisodeRunner> logger,
        CancellationToken cancellationToken)
    {
        this.trainingSeed = trainingSeed;
        NextEpisode = firstEpisode;
        reward = new TrainingReward(
            settings.ExitReward, settings.Penalty, stage.Settings.MaxTurns * settings.ActorSpeed);
        setup = new EpisodeSetup
        {
            Seed = 0,
            Map = new MapSettings
            {
                Width = stage.Settings.Width,
                Height = stage.Settings.Height,
                BlockSharePercent = settings.BlockSharePercent,
            },
            MaxTurns = stage.Settings.MaxTurns,
            ActorSpeed = settings.ActorSpeed,
            VisionRadius = settings.VisionRadius,
            ActorBrain = BrainKind.TrainedModel,
            Model = new LearningModel(settings.VisionRadius),
        };

        var inputSize = modelInputs.GetSize(ModelInputVersion.WithoutEnemies, settings.VisionRadius);
        inputs = [.. Enumerable.Range(0, stage.Games).Select(_ => new float[inputSize])];
        completed = new CompletedDecision[stage.Games];
        deciders = new DecidingActor[stage.Games];
        games = [.. inputs.Select(input => new TrainingGame(modelInputs, input, logger))];
        cancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
    }

    /// <summary>The number of the next episode that starts.</summary>
    public int NextEpisode { get; private set; }

    /// <summary>Of the ended episodes.</summary>
    public StageCounts Counts => outcomes.Counts;

    /// <summary>Starts all games and returns the actor of each that decides first. Called once.</summary>
    public async Task<IReadOnlyList<DecidingActor>> StartAsync()
    {
        for (var index = 0; index < games.Length; index++)
        {
            await StartEpisodeAsync(games[index]);
            SetDecider(index);
        }

        return deciders;
    }

    /// <summary>
    /// One step of every game. Where an episode has ended the next one starts. The result is valid until the next call.
    /// </summary>
    /// <param name="actions">One for each game.</param>
    public async ValueTask<TrainerStep> PlayStepAsync(IReadOnlyList<ActorAction> actions)
    {
        for (var index = 0; index < games.Length; index++)
        {
            var game = games[index];
            var (actor, stepsLeftInTurn) = (game.ActorId, game.StepsLeftInTurn);
            var result = await game.PlayStepAsync(actions[index]);
            completed[index] = new CompletedDecision(
                index,
                actor,
                reward.Calculate(actions[index], stepsLeftInTurn, result?.Outcome == EpisodeOutcome.ExitReached),
                Ended: result is not null);
            if (result is not null)
            {
                outcomes.Add(result);
                await StartEpisodeAsync(game);
            }

            SetDecider(index);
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

    private void SetDecider(int index) =>
        deciders[index] = new DecidingActor(index, games[index].ActorId, ActorSide.Hero, inputs[index]);

    private ValueTask StartEpisodeAsync(TrainingGame game)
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
