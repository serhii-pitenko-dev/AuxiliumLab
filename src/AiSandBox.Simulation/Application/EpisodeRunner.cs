using AiSandBox.Simulation.Contracts;
using AiSandBox.Simulation.Domain;
using Microsoft.Extensions.Logging;

namespace AiSandBox.Simulation.Application;

/// <summary>The simulation loop of one episode. Keeps no state: everything of an episode is local to its run.</summary>
internal sealed partial class EpisodeRunner(IDecisionService decisionService, ILogger<EpisodeRunner> logger)
    : IEpisodeRunner
{
    public async Task<EpisodeResult> RunAsync(
        EpisodeSetup setup,
        IEpisodeListener listener,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(setup);
        ArgumentNullException.ThrowIfNull(listener);
        var validSetup = EpisodeSetupValidator.Validate(setup);
        EpisodeSetupValidator.CheckModel(validSetup);

        LogStart(validSetup);
        EpisodeResult result;
        try
        {
            result = await PlayAsync(validSetup, listener, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            LogCancelled(validSetup.Seed);
            throw;
        }
        catch (Exception exception)
        {
            LogFailed(validSetup.Seed, exception.GetType());
            throw;
        }

        LogFinished(result.Seed, result.Outcome, result.Turns, result.Steps, result.BlockedSteps);
        return result;
    }

    private async Task<EpisodeResult> PlayAsync(
        EpisodeSetup setup,
        IEpisodeListener listener,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var initialState = setup.InitialState ?? MapGenerator.Generate(setup.Map!, setup.Seed);
        var episode = new Episode(new World(initialState, setup.VisionRadius), setup);
        var session = decisionService.StartEpisode(
            new DecisionSetup(setup.Seed, [new ActorSetup(episode.ActorId, setup.ActorBrain)])
            {
                VisionRadius = setup.VisionRadius,
                ActorSpeed = setup.ActorSpeed,
                Model = setup.Model,
            });
        await listener.OnStartedAsync(initialState);

        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var observation = episode.Observe();
            var action = await DecideAsync(session, observation, cancellationToken);
            var step = episode.Apply(action);
            LogStep(
                step.Number,
                step.Turn,
                step.ActorId.Value,
                observation.Position.X,
                observation.Position.Y,
                observation.StepsLeftInTurn,
                step.Action,
                step.Result);
            await listener.OnStepAsync(step);

            // Before the token is checked again: an episode whose last step was applied is finished, not cancelled.
            if (episode.Result is { } result)
            {
                if (listener is ILastObservationListener lastObservationListener)
                {
                    await lastObservationListener.OnEndedAsync(episode.Observe());
                }

                return result;
            }
        }
    }

    private static async ValueTask<ActorAction> DecideAsync(
        IEpisodeDecisions session,
        Observation observation,
        CancellationToken cancellationToken)
    {
        var pending = session.DecideAsync([observation], cancellationToken);

        // Also stops waiting for a brain that ignores the token. Its late answer is dropped.
        var decisions = pending.IsCompleted
            ? await pending
            : await pending.AsTask().WaitAsync(cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();

        if (decisions is not [var decision])
        {
            throw new InvalidDecisionException(
                $"One decision was expected, for actor {observation.ActorId.Value}, but there are {decisions?.Count ?? 0}.");
        }

        if (decision.ActorId != observation.ActorId)
        {
            throw new InvalidDecisionException(
                $"A decision was expected for actor {observation.ActorId.Value}, but it is for actor {decision.ActorId.Value}.");
        }

        if (!Enum.IsDefined(decision.Action))
        {
            throw new InvalidDecisionException(
                $"The action {decision.Action} of actor {decision.ActorId.Value} is not known.");
        }

        return decision.Action;
    }

    private void LogStart(EpisodeSetup setup)
    {
        if (setup.Map is { } map)
        {
            LogStartedOnGeneratedMap(
                setup.Seed,
                map.Width,
                map.Height,
                map.BlockSharePercent,
                setup.MaxTurns,
                setup.ActorSpeed,
                setup.VisionRadius,
                setup.ActorBrain);
        }
        else
        {
            LogStartedFromReadyState(
                setup.Seed,
                setup.InitialState!.Width,
                setup.InitialState.Height,
                setup.MaxTurns,
                setup.ActorSpeed,
                setup.VisionRadius,
                setup.ActorBrain);
        }
    }

    [LoggerMessage(
        LogLevel.Debug,
        "Episode started: seed {Seed}, generated map {Width}x{Height} with {BlockSharePercent}% blocks, "
        + "at most {MaxTurns} turns, actor speed {ActorSpeed}, vision radius {VisionRadius}, brain {ActorBrain}")]
    private partial void LogStartedOnGeneratedMap(
        long seed, int width, int height, int blockSharePercent, int maxTurns, int actorSpeed, int visionRadius,
        BrainKind actorBrain);

    [LoggerMessage(
        LogLevel.Debug,
        "Episode started: seed {Seed}, ready state {Width}x{Height}, "
        + "at most {MaxTurns} turns, actor speed {ActorSpeed}, vision radius {VisionRadius}, brain {ActorBrain}")]
    private partial void LogStartedFromReadyState(
        long seed, int width, int height, int maxTurns, int actorSpeed, int visionRadius,
        BrainKind actorBrain);

    [LoggerMessage(
        LogLevel.Debug,
        "Step {Step} of turn {Turn}: actor {ActorId} at ({X}, {Y}) with {StepsLeft} steps left: {Action}, {Result}")]
    private partial void LogStep(
        int step, int turn, int actorId, int x, int y, int stepsLeft, ActorAction action, StepResult result);

    [LoggerMessage(
        LogLevel.Debug,
        "Episode finished: seed {Seed}, {Outcome}, {Turns} turns, {Steps} steps, {BlockedSteps} blocked")]
    private partial void LogFinished(long seed, EpisodeOutcome outcome, int turns, int steps, int blockedSteps);

    [LoggerMessage(LogLevel.Debug, "Episode cancelled: seed {Seed}")]
    private partial void LogCancelled(long seed);

    [LoggerMessage(LogLevel.Debug, "Episode failed: seed {Seed}, {ExceptionType}")]
    private partial void LogFailed(long seed, Type exceptionType);
}
