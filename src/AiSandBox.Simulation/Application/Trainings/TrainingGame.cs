using AiSandBox.Simulation.Contracts;
using Microsoft.Extensions.Logging;

namespace AiSandBox.Simulation.Application.Trainings;

/// <summary>
/// One game: plays one episode after another with the normal episode loop, whose decisions come from outside. Between two
/// steps it waits for the next action. Used by one caller, one call after another.
/// </summary>
internal sealed class TrainingGame : IDecisionService, IEpisodeDecisions, ILastObservationListener
{
    private readonly EpisodeRunner runner;
    private readonly IModelInputs inputs;
    private readonly Memory<float> input;

    /// <summary>Used again for every step: the loop reads it before the next one.</summary>
    private readonly ActorDecision[] decision = new ActorDecision[1];

    private IModelInput memory = null!;
    private Memory<float> lastInput;
    private ActorId actorId;

    /// <summary>The caller waits for it. Replaced by the caller before it lets the episode go on.</summary>
    private TaskCompletionSource observed = null!;

    /// <summary>The episode waits for it. Replaced by the episode before it lets the caller go on.</summary>
    private TaskCompletionSource<IReadOnlyList<ActorDecision>> decided = null!;

    /// <summary>Null before the first one.</summary>
    private Task<EpisodeResult>? episode;

    /// <param name="input">Where the input for the next action is written, always the same place.</param>
    public TrainingGame(IModelInputs inputs, Memory<float> input, ILogger<EpisodeRunner> logger)
    {
        this.inputs = inputs;
        this.input = input;
        runner = new EpisodeRunner(this, logger);
    }

    /// <summary>Before the next action.</summary>
    public int StepsLeftInTurn { get; private set; }

    /// <summary>Returns when the first input of the episode is written.</summary>
    /// <param name="cancellationToken">Ends the episode at any time.</param>
    public async ValueTask StartEpisodeAsync(EpisodeSetup setup, CancellationToken cancellationToken)
    {
        memory = inputs.StartEpisode(setup.VisionRadius, setup.ActorSpeed);
        observed = NewSignal();
        episode = runner.RunAsync(setup, this, cancellationToken);
        if (await WaitAsync(episode) is not null)
        {
            throw new InvalidOperationException("An episode has ended before its first step.");
        }
    }

    /// <summary>Returns when the next input is written, or with the result when the episode has ended.</summary>
    /// <param name="lastInputPlace">Where the input after the last step is written when it is this one.</param>
    public ValueTask<EpisodeResult?> PlayStepAsync(ActorAction action, Memory<float> lastInputPlace)
    {
        lastInput = lastInputPlace;
        observed = NewSignal();
        decision[0] = new ActorDecision(actorId, action);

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

    IEpisodeDecisions IDecisionService.StartEpisode(DecisionSetup setup) => this;

    ValueTask<IReadOnlyList<ActorDecision>> IEpisodeDecisions.DecideAsync(
        IReadOnlyList<Observation> observations, CancellationToken cancellationToken)
    {
        var observation = observations[0];
        memory.Write(observation, input.Span);
        actorId = observation.ActorId;
        StepsLeftInTurn = observation.StepsLeftInTurn;
        var next = new TaskCompletionSource<IReadOnlyList<ActorDecision>>();
        decided = next;
        observed.SetResult();
        return new ValueTask<IReadOnlyList<ActorDecision>>(next.Task);
    }

    ValueTask IEpisodeListener.OnStartedAsync(WorldState initialState) => ValueTask.CompletedTask;

    ValueTask IEpisodeListener.OnStepAsync(EpisodeStep episodeStep) => ValueTask.CompletedTask;

    ValueTask ILastObservationListener.OnEndedAsync(Observation lastObservation)
    {
        memory.Write(lastObservation, lastInput.Span);
        return ValueTask.CompletedTask;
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

        return signal.IsCompleted ? null : await current;
    }

    /// <summary>If the episode has played on another thread, the caller must not go on inside of it.</summary>
    private static TaskCompletionSource NewSignal() => new(TaskCreationOptions.RunContinuationsAsynchronously);
}
