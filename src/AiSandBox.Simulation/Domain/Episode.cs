using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.Domain;

/// <summary>The rules of one episode: steps, turns, counters and the end conditions.</summary>
internal sealed class Episode(World world, EpisodeSetup setup)
{
    private int turn = 1;
    private int stepsLeftInTurn = setup.ActorSpeed;
    private int steps;
    private int blockedSteps;
    private StepResult? previousResult;

    public ActorId ActorId => world.ActorId;

    /// <summary>Null until the episode has ended.</summary>
    public EpisodeResult? Result { get; private set; }

    public Observation Observe() => world.Observe(stepsLeftInTurn, previousResult);

    /// <summary>Applies one action of the actor to the world.</summary>
    public EpisodeStep Apply(ActorAction action)
    {
        if (Result is not null)
        {
            throw new InvalidOperationException("The episode has ended.");
        }

        StepResult result;
        IReadOnlyList<ObjectMove> changes = [];
        if (action == ActorAction.Stay)
        {
            result = StepResult.Stayed;
        }
        else if (world.TryMoveActor(action, out var change))
        {
            result = StepResult.Moved;
            changes = [change];
        }
        else
        {
            result = StepResult.Blocked;
            blockedSteps++;
        }

        steps++;
        stepsLeftInTurn = action == ActorAction.Stay ? 0 : stepsLeftInTurn - 1;
        previousResult = result;
        var step = new EpisodeStep(steps, turn, ActorId, action, result, changes);
        CheckEnd();
        return step;
    }

    /// <summary>Ends the episode or, when the turn is used up, starts the next one.</summary>
    private void CheckEnd()
    {
        if (world.ActorIsOnExit)
        {
            End(EpisodeOutcome.ExitReached);
        }
        else if (stepsLeftInTurn == 0 && turn == setup.MaxTurns)
        {
            End(EpisodeOutcome.TurnLimitReached);
        }
        else if (stepsLeftInTurn == 0)
        {
            turn++;
            stepsLeftInTurn = setup.ActorSpeed;
        }
    }

    private void End(EpisodeOutcome outcome) =>
        Result = new EpisodeResult(outcome, turn, steps, blockedSteps, setup.Seed, world.ShortestPath);
}
