using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.Domain;

/// <summary>
/// The rules of one episode: whose turn it is, steps, counters and the end conditions. In every turn the hero makes all its
/// steps, then every enemy all of its own.
/// </summary>
internal sealed class Episode
{
    private readonly World world;
    private readonly EpisodeSetup setup;
    private readonly ActorSetup[] actors;

    // Of every actor.
    private readonly int[] stepsLeftInTurn;
    private readonly StepResult?[] previousResults;

    private int turn = 1;

    /// <summary>The place of the acting actor in the list.</summary>
    private int current = World.Hero;

    private int allSteps;
    private int heroSteps;
    private int heroBlockedSteps;
    private int enemyStepsBlockedByEnemy;

    /// <summary>In the last step, which then has ended the episode.</summary>
    private bool walkedIntoEnemy;

    public Episode(World world, EpisodeSetup setup)
    {
        this.world = world;
        this.setup = setup;
        actors = [.. Enumerable.Range(0, world.ActorCount).Select(actor => CreateActor(world.GetId(actor), actor, setup))];
        Actors = Array.AsReadOnly(actors);
        stepsLeftInTurn = [.. actors.Select(actor => actor.Speed)];
        previousResults = new StepResult?[actors.Length];
    }

    /// <summary>All actors with their own settings: the hero first, then the enemies in the order of their ids.</summary>
    public IReadOnlyList<ActorSetup> Actors { get; }

    /// <summary>The actor that makes the next step. After the end the one that made the last step.</summary>
    public ActorSetup Current => actors[current];

    /// <summary>Null until the episode has ended.</summary>
    public EpisodeResult? Result { get; private set; }

    /// <summary>What <see cref="Current"/> sees now.</summary>
    public Observation Observe() =>
        world.Observe(current, Current.VisionRadius, stepsLeftInTurn[current], previousResults[current]);

    /// <summary>Applies one action of <see cref="Current"/> to the world.</summary>
    /// <param name="action">What the actor does.</param>
    /// <param name="probabilities">Only kept in the step.</param>
    public EpisodeStep Apply(ActorAction action, MoveProbabilities? probabilities = null)
    {
        if (Result is not null)
        {
            throw new InvalidOperationException("The episode has ended.");
        }

        StepResult result;
        IReadOnlyList<ObjectMove> changes = [];
        var hitWall = false;
        if (action == ActorAction.Stay)
        {
            result = StepResult.Stayed;
        }
        else
        {
            walkedIntoEnemy = current == World.Hero && world.HeroWouldEnterVisibleEnemy(action, Current.VisionRadius);
            var moved = world.TryMove(current, action, out var change);
            hitWall = moved == MoveResult.BlockedByWall;
            enemyStepsBlockedByEnemy += moved == MoveResult.BlockedByEnemy ? 1 : 0;
            (result, changes) = moved == MoveResult.Moved ? (StepResult.Moved, [change]) : (StepResult.Blocked, changes);
        }

        allSteps++;
        if (current == World.Hero)
        {
            heroSteps++;
            heroBlockedSteps += result == StepResult.Blocked ? 1 : 0;
        }

        stepsLeftInTurn[current] = action == ActorAction.Stay ? 0 : stepsLeftInTurn[current] - 1;
        previousResults[current] = result;
        var step = new EpisodeStep(allSteps, turn, Current.Id, action, result, changes)
        {
            HitWall = hitWall,
            Probabilities = probabilities,
        };
        GoOn();
        return step;
    }

    /// <summary>Ends the episode or, when the actor has used up its turn, goes on with the next one.</summary>
    private void GoOn()
    {
        if (world.HeroIsOnExit)
        {
            End(EpisodeOutcome.ExitReached);
        }
        else if (world.CaughtBy is { } enemy)
        {
            End(EpisodeOutcome.Caught, enemy);
        }
        else if (stepsLeftInTurn[current] == 0)
        {
            StartNextTurn();
        }
    }

    private void StartNextTurn()
    {
        if (current == actors.Length - 1)
        {
            if (turn == setup.MaxTurns)
            {
                End(EpisodeOutcome.TurnLimitReached);
                return;
            }

            turn++;
            current = World.Hero;
        }
        else
        {
            current++;
        }

        stepsLeftInTurn[current] = Current.Speed;
    }

    private void End(EpisodeOutcome outcome, int? caughtBy = null) =>
        Result = new EpisodeResult(outcome, turn, heroSteps, heroBlockedSteps, setup.Seed, world.ShortestPath)
        {
            AllSteps = allSteps,
            CaughtBy = caughtBy is { } enemy ? world.GetId(enemy) : null,
            CaughtByNumber = caughtBy,
            WalkedIntoEnemy = walkedIntoEnemy,
            EnemyStepsBlockedByEnemy = enemyStepsBlockedByEnemy,
        };

    private static ActorSetup CreateActor(ActorId id, int actor, EpisodeSetup setup) => actor == World.Hero
        ? new ActorSetup(id, ActorSide.Hero, setup.ActorBrain)
        {
            Speed = setup.ActorSpeed,
            VisionRadius = setup.VisionRadius,
            Model = setup.Model,
        }
        : new ActorSetup(id, ActorSide.Enemy, setup.Enemies.Brain)
        {
            Speed = setup.Enemies.Speed,
            VisionRadius = setup.Enemies.VisionRadius,
            Model = setup.EnemyModel,
        };
}
