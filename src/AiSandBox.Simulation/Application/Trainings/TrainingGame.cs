using AiSandBox.Simulation.Contracts;
using AiSandBox.Simulation.Domain;
using Microsoft.Extensions.Logging;

namespace AiSandBox.Simulation.Application.Trainings;

/// <summary>
/// One game: plays one episode after another with the normal episode loop. The decisions of the actors that learn come from
/// outside; those of the others are made by the normal brains. The episode goes on until an actor that learns needs an action, or
/// to its end. Used by one caller, one call after another.
/// </summary>
internal sealed class TrainingGame : IDecisionService, IEpisodeDecisions, IEpisodeListener
{
    private readonly IDecisionService brains;
    private readonly IModelInputs inputs;
    private readonly int inputVersion;
    private readonly IReadOnlyDictionary<ActorSide, Memory<float>> inputOfSide;
    private readonly EpisodeRunner runner;

    /// <summary>Used again for every step: the loop reads it before the next one.</summary>
    private readonly ActorDecision[] decision = new ActorDecision[1];

    /// <summary>Of the actors that do not learn. Null when there are none.</summary>
    private IEpisodeDecisions? others;

    /// <summary>The caller waits for it. Replaced by the caller before it lets the episode go on.</summary>
    private TaskCompletionSource observed = null!;

    /// <summary>The episode waits for it. Replaced by the episode before it lets the caller go on.</summary>
    private TaskCompletionSource<IReadOnlyList<ActorDecision>> decided = null!;

    /// <summary>Null before the first one.</summary>
    private Task<EpisodeResult>? episode;

    /// <param name="brains">For the actors that do not learn.</param>
    /// <param name="inputs">For those that learn.</param>
    /// <param name="inputVersion">Of all inputs.</param>
    /// <param name="inputOfSide">
    /// The sides that learn and where the inputs of their actors are written: there is never more than one that waits.
    /// </param>
    /// <param name="logger">Of the episode loop.</param>
    public TrainingGame(
        IDecisionService brains,
        IModelInputs inputs,
        int inputVersion,
        IReadOnlyDictionary<ActorSide, Memory<float>> inputOfSide,
        ILogger<EpisodeRunner> logger)
    {
        this.brains = brains;
        this.inputs = inputs;
        this.inputVersion = inputVersion;
        this.inputOfSide = inputOfSide;
        runner = new EpisodeRunner(this, logger);
    }

    /// <summary>The actors of the episode that learn, in its order. Also after its end, until the next one starts.</summary>
    public IReadOnlyList<LearningActor> Learners { get; private set; } = [];

    /// <summary>
    /// The enemies in the first state of the episode. Can be fewer than were set. Also after its end, until the next one starts.
    /// </summary>
    public int PlacedEnemies { get; private set; }

    /// <summary>Who waits for the next action. Null before the first episode and after the end of one.</summary>
    public LearningActor? Decider { get; private set; }

    /// <summary>
    /// Returns when the input of the first decider is written, or with the result when the episode has ended without one.
    /// </summary>
    /// <param name="setup">Of the episode.</param>
    /// <param name="cancellationToken">Ends the episode at any time.</param>
    public ValueTask<EpisodeResult?> StartEpisodeAsync(EpisodeSetup setup, CancellationToken cancellationToken)
    {
        observed = NewSignal();
        episode = runner.RunAsync(setup, this, cancellationToken);
        return WaitAsync(episode);
    }

    /// <summary>Returns when the next input is written, or with the result when the episode has ended.</summary>
    /// <param name="action">Of the decider.</param>
    public ValueTask<EpisodeResult?> PlayStepAsync(ActorAction action)
    {
        observed = NewSignal();
        Decider!.Decide(action);
        decision[0] = new ActorDecision(Decider.Id, action);

        // The episode goes on at once on this thread, up to its next decision or its end.
        decided.SetResult(decision);
        return WaitAsync(episode!);
    }

    /// <summary>Waits until the episode, which was cancelled, has ended. Never throws.</summary>
    public async Task WaitForEndAsync()
    {
        if (episode is not null)
        {
            await ((Task)episode).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        }
    }

    IEpisodeDecisions IDecisionService.StartEpisode(DecisionSetup setup)
    {
        var learners = new List<LearningActor>();
        var withBrain = new List<ActorSetup>();
        foreach (var actor in setup.Actors)
        {
            if (inputOfSide.TryGetValue(actor.Side, out var input))
            {
                learners.Add(new LearningActor(
                    actor.Id,
                    actor.Side,
                    inputs.StartEpisode(inputVersion, actor.Side, actor.VisionRadius, actor.Speed),
                    input));
            }
            else
            {
                withBrain.Add(actor);
            }
        }

        Learners = learners;
        others = withBrain.Count == 0 ? null : brains.StartEpisode(setup with { Actors = withBrain });
        return this;
    }

    ValueTask<IReadOnlyList<ActorDecision>> IEpisodeDecisions.DecideAsync(
        IReadOnlyList<Observation> observations, CancellationToken cancellationToken)
    {
        // The episode loop asks one actor at a time.
        var observation = observations[0];
        if (FindLearner(observation.ActorId) is not { } learner)
        {
            return others!.DecideAsync(observations, cancellationToken);
        }

        learner.Observe(observation);
        Decider = learner;
        var next = new TaskCompletionSource<IReadOnlyList<ActorDecision>>();
        decided = next;
        observed.SetResult();
        return new ValueTask<IReadOnlyList<ActorDecision>>(next.Task);
    }

    ValueTask IEpisodeListener.OnStartedAsync(WorldState initialState)
    {
        PlacedEnemies = initialState.CountEnemies();
        return ValueTask.CompletedTask;
    }

    /// <summary>Comes before the actor is asked again and before the result, so the decision of the step is still open.</summary>
    ValueTask IEpisodeListener.OnStepAsync(EpisodeStep episodeStep)
    {
        if (episodeStep.HitWall)
        {
            FindLearner(episodeStep.ActorId)?.HitWall();
        }

        return ValueTask.CompletedTask;
    }

    private LearningActor? FindLearner(ActorId id)
    {
        foreach (var learner in Learners)
        {
            if (learner.Id == id)
            {
                return learner;
            }
        }

        return null;
    }

    /// <summary>Null when the episode waits for an action. Its own exception when it has failed or was cancelled.</summary>
    private async ValueTask<EpisodeResult?> WaitAsync(Task<EpisodeResult> current)
    {
        // Almost always one of them is done already, because the episode has played on this thread.
        var signal = observed.Task;
        if (!signal.IsCompleted && !current.IsCompleted)
        {
            await Task.WhenAny(signal, current);
        }

        if (signal.IsCompleted)
        {
            return null;
        }

        Decider = null;
        return await current;
    }

    /// <summary>If the episode has played on another thread, the caller must not go on inside of it.</summary>
    private static TaskCompletionSource NewSignal() => new(TaskCreationOptions.RunContinuationsAsynchronously);
}
