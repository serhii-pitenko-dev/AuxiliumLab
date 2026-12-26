using AiSandBox.SharedKernel;
using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Decision.Domain;

/// <summary>One enemy with the Chaser brain in one episode: what it remembers and how it decides (spec 0014, requirement 10).</summary>
/// <param name="generator">Its own sequence. Only a random step takes a number from it.</param>
internal sealed class ChaserActor(Pcg32 generator)
{
    /// <summary>Null before the first observation, which has the size of the grid.</summary>
    private CellMemory? memory;

    /// <summary>The cells that it cannot enter now, besides the remembered blocks. Made anew for every step.</summary>
    private CellSet? closed;

    /// <summary>
    /// Where its move was blocked in this turn. Not remembered longer, because it can have been an enemy that it does not see.
    /// </summary>
    private readonly List<Position> blockedInTurn = [];

    /// <summary>Where it last saw the hero.</summary>
    private Position? lastSeen;

    /// <summary>The cell that the previous action wanted to enter. Null before the first one and after <i>stay</i>.</summary>
    private Position? entered;

    private int stepsLeft;

    public ActorAction Decide(Observation observation)
    {
        memory ??= new CellMemory(observation.GridWidth, observation.GridHeight, unknownIsFree: true);
        closed ??= new CellSet(observation.GridWidth, observation.GridHeight);
        memory.Add(observation);
        RememberBlockedMove(observation);
        CloseCells(memory, closed);

        var action = Chase(memory, closed, observation.Position) ?? RandomDecisionMaker.Draw(generator);
        entered = Moves.GetTarget(observation.Position, action);
        return action;
    }

    private void RememberBlockedMove(Observation observation)
    {
        // Within a turn the number of steps left always gets smaller.
        if (observation.StepsLeftInTurn >= stepsLeft)
        {
            blockedInTurn.Clear();
        }
        else if (observation.PreviousResult == StepResult.Blocked && entered is { } blocked)
        {
            blockedInTurn.Add(blocked);
        }

        stepsLeft = observation.StepsLeftInTurn;
    }

    private void CloseCells(CellMemory memory, CellSet closed)
    {
        closed.Clear();
        if (memory.Exit is { } exit)
        {
            closed.Add(exit);
        }

        foreach (var (kind, position) in memory.VisibleActors)
        {
            if (kind == GridObjectKind.Enemy)
            {
                closed.Add(position);
            }
        }

        foreach (var position in blockedInTurn)
        {
            closed.Add(position);
        }
    }

    /// <summary>The first two rules. Null when none of them applies.</summary>
    private ActorAction? Chase(CellMemory memory, CellSet closed, Position actor)
    {
        foreach (var (kind, position) in memory.VisibleActors)
        {
            if (kind == GridObjectKind.Actor)
            {
                lastSeen = position;
                return FindFirstMove(memory, closed, actor, position);
            }
        }

        if (lastSeen is not { } goal)
        {
            return null;
        }

        // Null also when it stands there already.
        var action = FindFirstMove(memory, closed, actor, goal);
        if (action is null)
        {
            lastSeen = null;
        }

        return action;
    }

    private static ActorAction? FindFirstMove(CellMemory memory, CellSet closed, Position actor, Position goal) =>
        closed.Contains(goal)
            ? null
            : Moves.FindFirstOfPath(memory, memory.FindDistancesFromGoal(goal, closed, until: actor), actor);
}
