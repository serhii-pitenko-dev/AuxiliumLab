using AiSandBox.Api.Dtos;
using AiSandBox.SharedKernel;
using AiSandBox.Simulation.Contracts;
using AiSandBox.Simulation.UnitTests;

namespace AiSandBox.Heavy.IntegrationTests;

/// <summary>A decision of the opponent, as Host has made it.</summary>
internal readonly record struct OpponentDecision(int Actor, ActorAction Action);

/// <summary>What the trainer has to get for one completed decision.</summary>
internal readonly record struct ExpectedCompletion(int Game, int Actor, bool IsHero, double Reward, bool Ended);

/// <summary>What the trainer has to get for an actor that decides.</summary>
internal sealed record ExpectedDecider(int Game, int Actor, bool IsHero, float[] Input);

/// <summary>The rewards of a side that learns, as the user has given them.</summary>
/// <param name="Wall">Spec 0023, requirement 10: the price of a hit into a wall. 0 is a training of before that feature.</param>
internal sealed record RewardsBySpec(double HeroAtExit, double HeroCaught, double Bonus, double Steps, double Wall = 0);

/// <summary>A side that learns.</summary>
internal sealed record LearnerBySpec(int Radius, RewardsBySpec Rewards);

/// <summary>An ended episode.</summary>
/// <param name="Enemies">How many were placed.</param>
/// <param name="HeroReward">Everything that it has earned, when it learns. 0 when it has never decided.</param>
/// <param name="EnemyRewards">Of all enemies together.</param>
/// <param name="Collisions">Spec 0021, requirement 12. The episode is one that the hero has ended itself: 1, otherwise 0.</param>
/// <param name="WalkedIntoUnseen">The hero has ended it by a step to an enemy that it did not see.</param>
internal readonly record struct EpisodeBySpec(
    EpisodeOutcome Outcome,
    int HeroSteps,
    int Enemies,
    double HeroReward,
    double EnemyRewards,
    CollisionSumsDto Collisions,
    bool WalkedIntoUnseen);

/// <summary>What has happened to a step.</summary>
internal enum MoveBySpec
{
    Free,

    /// <summary>By the edge of the map or a block.</summary>
    HitWall,

    /// <summary>An enemy cannot walk into the exit.</summary>
    BlockedByExit,
    BlockedByEnemy,
}

/// <summary>
/// The games of one stage of a training with enemies in which one side learns or both, a second time and from the text of spec 0014
/// (requirements 4 to 7, 13, 17 and 21). It uses nothing of the engine but the map at the start of an episode.
/// </summary>
/// <param name="getMap">From the number of an episode to its map.</param>
/// <param name="getOpponent">From the number of an episode to what the opponent has decided in it, in this order.</param>
/// <param name="heroRadius">How far the hero sees, whoever plays it. -1: the whole map.</param>
/// <param name="hero">Null when it is the opponent.</param>
/// <param name="enemies">Null when they are the opponents.</param>
/// <param name="seesEnemies">Whether the input has version 2.</param>
internal sealed class TrainingBySpec(
    Func<int, WorldState> getMap,
    Func<int, IReadOnlyList<OpponentDecision>> getOpponent,
    int heroRadius,
    LearnerBySpec? hero,
    LearnerBySpec? enemies,
    bool seesEnemies,
    int heroSpeed,
    int enemySpeed,
    int maxTurns)
{
    private const int FreshTurns = 10;

    private readonly List<ExpectedCompletion> completed = [];
    private IEnumerator<ExpectedDecider?>[] games = [];
    private ActorAction[] chosen = [];

    /// <summary>The number of the last episode that has started, in this stage or before.</summary>
    public int LastEpisode { get; private set; }

    /// <summary>In the order in which the episodes have ended.</summary>
    public List<EpisodeBySpec> Outcomes { get; } = [];

    /// <summary>By game: whether its episode, which goes on, has already earned something.</summary>
    public bool[] HasEarned { get; private set; } = [];

    /// <summary>What has happened to the steps of those who learn.</summary>
    public HashSet<(bool IsHero, MoveBySpec Result)> Results { get; } = [];

    /// <summary>Of episodes in which nobody who learns has decided.</summary>
    public int WithoutDecision { get; private set; }

    /// <param name="lastEpisode">Of the stage before.</param>
    public IReadOnlyList<ExpectedDecider> Start(int count, int lastEpisode)
    {
        LastEpisode = lastEpisode;
        chosen = new ActorAction[count];
        HasEarned = new bool[count];
        games = [.. Enumerable.Range(0, count).Select(game => Play(game).GetEnumerator())];
        return Play([], []).Deciders;
    }

    /// <summary>Every game goes on until the trainer is needed, or until a whole episode has passed without it.</summary>
    /// <param name="deciders">Those of the message before.</param>
    /// <param name="actions">One for each of them.</param>
    public (IReadOnlyList<ExpectedCompletion> Completed, IReadOnlyList<ExpectedDecider> Deciders) Play(
        IReadOnlyList<ExpectedDecider> deciders, IReadOnlyList<int> actions)
    {
        completed.Clear();
        foreach (var (decider, action) in deciders.Zip(actions))
        {
            chosen[decider.Game] = (ActorAction)action;
        }

        var next = new List<ExpectedDecider>();
        foreach (var game in games)
        {
            Assert.IsTrue(game.MoveNext());
            if (game.Current is { } decider)
            {
                next.Add(decider);
            }
        }

        return ([.. completed], next);
    }

    /// <summary>One game without an end. Null: a whole episode has passed without a decision of the trainer.</summary>
    private IEnumerable<ExpectedDecider?> Play(int game)
    {
        while (true)
        {
            var number = ++LastEpisode;
            var world = new World(getMap(number));
            var opponent = new Queue<OpponentDecision>(getOpponent(number));
            var memories = new Dictionary<int, Memory>();
            var open = new Dictionary<int, double>();
            var earned = new Dictionary<int, double>();
            HasEarned[game] = false;
            var blocked = new HashSet<int>();
            EpisodeOutcome? outcome = null;
            var (heroSteps, caughtBy) = (0, 0);
            var (blockedSteps, enemySteps, stepsBlockedByEnemy) = (0, 0, 0);
            var (walkedIntoSeen, walkedIntoUnseen) = (false, false);
            for (var turn = 1; turn <= maxTurns && outcome is null; turn++)
            {
                foreach (var actor in world.Actors)
                {
                    var isHero = actor == world.Hero;
                    var speed = isHero ? heroSpeed : enemySpeed;
                    var learner = isHero ? hero : enemies;
                    for (var left = speed; left > 0 && outcome is null; left--)
                    {
                        ActorAction action;
                        if (learner is not null)
                        {
                            if (!memories.TryGetValue(actor, out var memory))
                            {
                                memories.Add(actor, memory = new Memory());
                            }

                            var input = Look(world, memory, learner.Radius, actor, turn, (float)left / speed, blocked.Contains(actor));
                            if (open.Remove(actor, out var earlier))
                            {
                                completed.Add(new ExpectedCompletion(game, actor, isHero, earlier, Ended: false));
                                earned[actor] = earned.GetValueOrDefault(actor) + earlier;
                                HasEarned[game] |= earlier != 0;
                            }

                            yield return new ExpectedDecider(game, actor, isHero, input);
                            action = chosen[game];
                            open.Add(actor, learner.Rewards.Steps / (maxTurns * speed) * (action == ActorAction.Stay ? left : 1));
                        }
                        else
                        {
                            var decision = opponent.Dequeue();
                            Assert.AreEqual(actor, decision.Actor, $"Episode {number}: the opponent that decides");
                            action = decision.Action;
                        }

                        heroSteps += isHero ? 1 : 0;
                        enemySteps += isHero ? 0 : 1;
                        if (action == ActorAction.Stay)
                        {
                            blocked.Remove(actor);
                            break;
                        }

                        var before = world.Cells[actor];
                        var result = world.Move(actor, action);
                        if (result == MoveBySpec.Free)
                        {
                            blocked.Remove(actor);
                        }
                        else
                        {
                            blocked.Add(actor);
                            blockedSteps += isHero ? 1 : 0;
                            stepsBlockedByEnemy += result == MoveBySpec.BlockedByEnemy ? 1 : 0;
                        }

                        // A price belongs to the decision that is open now, and is paid when that one is completed.
                        if (learner is not null)
                        {
                            Results.Add((isHero, result));
                            open[actor] += result == MoveBySpec.HitWall ? learner.Rewards.Wall : 0;
                        }

                        if (world.HeroIsAtExit)
                        {
                            outcome = EpisodeOutcome.ExitReached;
                        }
                        else if (world.FindCatcher() is { } catcher)
                        {
                            (outcome, caughtBy) = (EpisodeOutcome.Caught, catcher);
                            var saw = isHero && CanSee(world, before, world.Cells[catcher], heroRadius);
                            (walkedIntoSeen, walkedIntoUnseen) = (saw, isHero && !saw);
                        }
                    }
                }
            }

            Assert.IsEmpty(opponent, $"Episode {number}: decisions of the opponent after the end");
            foreach (var (actor, steps) in open)
            {
                var isHero = actor == world.Hero;
                var rewards = (isHero ? hero : enemies)!.Rewards;
                completed.Add(new ExpectedCompletion(game, actor, isHero, steps + GetEnd(), Ended: true));
                earned[actor] = earned.GetValueOrDefault(actor) + steps + GetEnd();

                double GetEnd() => outcome switch
                {
                    EpisodeOutcome.ExitReached => rewards.HeroAtExit,
                    EpisodeOutcome.Caught => rewards.HeroCaught + (actor == caughtBy ? rewards.Bonus : 0),
                    _ => 0,
                };
            }

            Outcomes.Add(new EpisodeBySpec(
                outcome ?? EpisodeOutcome.TurnLimitReached,
                heroSteps,
                world.Actors.Length - 1,
                earned.GetValueOrDefault(world.Hero),
                earned.Where(item => item.Key != world.Hero).Sum(item => item.Value),
                new CollisionSumsDto(blockedSteps, walkedIntoSeen ? 1 : 0, enemySteps, stepsBlockedByEnemy),
                walkedIntoUnseen));
            HasEarned[game] = false;
            if (memories.Count == 0)
            {
                WithoutDecision++;
                yield return null;
            }
        }
    }

    /// <summary>The input of requirement 13 of spec 0014 and requirement 7 of spec 0013.</summary>
    private float[] Look(World world, Memory memory, int radius, int actor, int turn, float stepsLeft, bool wasBlocked)
    {
        var own = world.Cells[actor];
        var seen = world.Lines.FindVisible(own)
            .Where(cell => Square(cell.X - own.X) + Square(cell.Y - own.Y) <= Square(radius)).ToHashSet();
        memory.Known.UnionWith(seen);
        memory.Visited.Add(own);
        foreach (var other in world.Actors.Where(other => other != actor))
        {
            if (seen.Contains(world.Cells[other]))
            {
                memory.Sightings[other] = (world.Cells[other], turn);
            }
            else if (memory.Sightings.TryGetValue(other, out var last) && seen.Contains(last.Cell))
            {
                memory.Sightings.Remove(other);
            }
        }

        Position[] window =
        [
            .. from y in Enumerable.Range(own.Y - radius, (2 * radius) + 1)
               from x in Enumerable.Range(own.X - radius, (2 * radius) + 1)
               select new Position(x, y),
        ];
        var isHero = actor == world.Hero;
        var groups = new List<Func<Position, float>>
        {
            cell => ToNumber(world.IsOutside(cell) || (memory.Known.Contains(cell) && world.Blocks.Contains(cell))),
            cell => ToNumber(memory.Known.Contains(cell) && cell == world.Exit),
            cell => ToNumber(world.IsOutside(cell) || memory.Known.Contains(cell)),
            cell => ToNumber(world.IsOutside(cell) || seen.Contains(cell)),
            cell => ToNumber(memory.Visited.Contains(cell)),
        };
        if (seesEnemies)
        {
            groups.Add(cell => GetFreshness(cell, other => (other == world.Hero) != isHero));
            groups.Add(cell => GetFreshness(cell, other => (other == world.Hero) == isHero));
        }

        return
        [
            .. groups.SelectMany(group => window.Select(group)),
            (float)own.X / world.Width, (float)own.Y / world.Height, world.Width / 100f, world.Height / 100f, stepsLeft,
            ToNumber(wasBlocked),
        ];

        float GetFreshness(Position cell, Func<int, bool> isOfGroup) => memory.Sightings
            .Where(sighting => isOfGroup(sighting.Key) && sighting.Value.Cell == cell)
            .Select(sighting => Math.Max(0, FreshTurns - turn + sighting.Value.Turn) / (float)FreshTurns)
            .DefaultIfEmpty(0)
            .Max();
    }

    private static bool CanSee(World world, Position own, Position cell, int radius) =>
        world.Lines.FindVisible(own).Contains(cell)
        && (radius == -1 || Square(cell.X - own.X) + Square(cell.Y - own.Y) <= Square(radius));

    private static int Square(int value) => value * value;

    private static float ToNumber(bool value) => value ? 1 : 0;

    /// <summary>What one actor has seen in this episode.</summary>
    private sealed class Memory
    {
        public HashSet<Position> Known { get; } = [];

        public HashSet<Position> Visited { get; } = [];

        public Dictionary<int, (Position Cell, int Turn)> Sightings { get; } = [];
    }

    private sealed class World
    {
        public World(WorldState start)
        {
            (Width, Height) = (start.Width, start.Height);
            Blocks = [.. start.Objects.Where(item => item.Kind == GridObjectKind.Block).Select(item => item.Position)];
            Exit = start.Objects.Single(item => item.Kind == GridObjectKind.Exit).Position;
            Hero = start.Objects.Single(item => item.Kind == GridObjectKind.Actor).Id;
            Actors =
            [
                Hero,
                .. start.Objects.Where(item => item.Kind == GridObjectKind.Enemy).Select(item => item.Id).Order(),
            ];
            Cells = start.Objects.Where(item => Actors.Contains(item.Id)).ToDictionary(item => item.Id, item => item.Position);
            Lines = new LinesOfSight(Width, Height, Blocks);
        }

        public int Width { get; }

        public int Height { get; }

        public HashSet<Position> Blocks { get; }

        public Position Exit { get; }

        public int Hero { get; }

        /// <summary>In the order of their turns.</summary>
        public int[] Actors { get; }

        public Dictionary<int, Position> Cells { get; }

        public LinesOfSight Lines { get; }

        public bool HeroIsAtExit => Cells[Hero] == Exit;

        public bool IsOutside(Position cell) => cell.X < 0 || cell.X >= Width || cell.Y < 0 || cell.Y >= Height;

        public int? FindCatcher() =>
            Actors.Where(actor => actor != Hero && Cells[actor] == Cells[Hero]).Select(actor => (int?)actor).SingleOrDefault();

        public MoveBySpec Move(int actor, ActorAction action)
        {
            var (x, y) = action switch
            {
                ActorAction.Up => (0, 1),
                ActorAction.Down => (0, -1),
                ActorAction.Left => (-1, 0),
                ActorAction.Right => (1, 0),
                ActorAction.UpLeft => (-1, 1),
                ActorAction.UpRight => (1, 1),
                ActorAction.DownLeft => (-1, -1),
                ActorAction.DownRight => (1, -1),
                _ => throw new ArgumentOutOfRangeException(nameof(action), action, "No move."),
            };
            var target = new Position(Cells[actor].X + x, Cells[actor].Y + y);
            if (IsOutside(target) || Blocks.Contains(target))
            {
                return MoveBySpec.HitWall;
            }

            if (actor != Hero && target == Exit)
            {
                return MoveBySpec.BlockedByExit;
            }

            if (actor != Hero && Actors.Any(other => other != Hero && other != actor && Cells[other] == target))
            {
                return MoveBySpec.BlockedByEnemy;
            }

            Cells[actor] = target;
            return MoveBySpec.Free;
        }
    }
}
