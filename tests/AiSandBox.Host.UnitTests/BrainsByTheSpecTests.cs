using AiSandBox.SharedKernel;
using AiSandBox.Simulation.Contracts;
using Microsoft.Extensions.DependencyInjection;

namespace AiSandBox.Host.UnitTests;

/// <summary>
/// Spec 0014, AC-8 to AC-10: in whole episodes of the real engine every step of the Chaser and of GoRight is the one that a
/// second, slow program of the rules gives (<see cref="ChaserBySpec"/>, <see cref="GoRightBySpec"/>). It uses nothing of
/// the brains. Cases calculated by hand are in the tests of Decision.
/// </summary>
[TestClass]
public sealed class BrainsByTheSpecTests
{
    private const int Seeds = 3000;

    /// <summary>In the order of spec 0012, requirement 4.</summary>
    private static readonly (ActorAction Action, int X, int Y)[] Moves =
    [
        (ActorAction.Right, 1, 0), (ActorAction.Left, -1, 0), (ActorAction.Up, 0, 1), (ActorAction.Down, 0, -1),
        (ActorAction.UpRight, 1, 1), (ActorAction.DownRight, 1, -1), (ActorAction.UpLeft, -1, 1), (ActorAction.DownLeft, -1, -1),
    ];

    public required TestContext TestContext { get; init; }

    /// <summary>Different sizes, speeds, radii and numbers of enemies. Every rule has to come up often.</summary>
    [TestMethod]
    [DataRow(BrainKind.GoRight, BrainKind.Chaser)]
    [DataRow(BrainKind.GoRight, BrainKind.Random)]
    [DataRow(BrainKind.Random, BrainKind.Chaser)]
    public async Task EveryStepIsThatOfTheRules(BrainKind hero, BrainKind enemies)
    {
        await using var factory = new HostFactory();
        var brain = factory.Services.GetRequiredService<IDecisionService>();
        var runnerType = factory.Services.GetRequiredService<IEpisodeRunner>().GetType();
        var rules = new SortedDictionary<string, int>(StringComparer.Ordinal);
        for (var seed = 1; seed <= Seeds; seed++)
        {
            var setup = new EpisodeSetup
            {
                Seed = seed,
                Map = new MapSettings
                {
                    Width = 4 + (seed % 13),
                    Height = 1 + (seed % 11),
                    BlockSharePercent = seed % 41,
                    EnemyCount = 1 + (seed % 6),
                    EnemyDistance = 1 + (seed % 4),
                },
                MaxTurns = 60,
                ActorSpeed = 1 + (seed % 4),
                VisionRadius = new[] { 5, 3, 1, 0, 2, -1, 4 }[seed % 7],
                ActorBrain = hero,
                Enemies = new EnemySettings
                {
                    Speed = 1 + (seed % 3), VisionRadius = new[] { 5, 0, 1, 2, 3 }[seed % 5], Brain = enemies,
                },
            };
            var compared = new Compared(brain, rules, $"Seed {seed}");
            var runner = (IEpisodeRunner)ActivatorUtilities.CreateInstance(factory.Services, runnerType, compared);
            await runner.RunAsync(setup, new NoListener(), TestContext.CancellationToken);
        }

        TestContext.WriteLine(string.Join(", ", rules));
        string[] expected =
        [
            .. enemies == BrainKind.Chaser
                ? new[] { "chaser 1: hero visible", "chaser 2: last place", "chaser 3: random", "chaser: blocked by nothing visible" } : [],
            .. hero == BrainKind.GoRight
                ? new[] { "goright 0: no enemy", "goright 1: exit in this turn", "goright 2: around", "goright 3: retreat in the zone" } : [],
        ];
        foreach (var rule in expected)
        {
            Assert.IsGreaterThan(50, rules.GetValueOrDefault(rule), rule);
        }
    }

    /// <summary>The moves from the nearest start to every cell that can be reached. A start is in it even when it is closed.</summary>
    private static Dictionary<Position, int> FindMoves(IEnumerable<Position> starts, Func<Position, bool> isOpen)
    {
        var moves = starts.ToDictionary(cell => cell, _ => 0);
        for (var number = 1; ; number++)
        {
            var next = moves.Where(item => item.Value == number - 1)
                .SelectMany(item => Moves.Select(move => new Position(item.Key.X + move.X, item.Key.Y + move.Y)))
                .Where(cell => !moves.ContainsKey(cell) && isOpen(cell))
                .ToHashSet();
            if (next.Count == 0)
            {
                return moves;
            }

            foreach (var cell in next)
            {
                moves.Add(cell, number);
            }
        }
    }

    /// <summary>The first move in the order of the spec to a cell that is one nearer to the goal. Null without a way.</summary>
    private static ActorAction? GoTo(Position from, Position goal, Func<Position, bool> isOpen)
    {
        if (from == goal || !isOpen(goal))
        {
            return null;
        }

        var moves = FindMoves([goal], cell => cell == from || isOpen(cell));
        if (!moves.TryGetValue(from, out var left))
        {
            return null;
        }

        return Moves.First(move =>
            moves.TryGetValue(new Position(from.X + move.X, from.Y + move.Y), out var there) && there == left - 1).Action;
    }

    private static Position GetTarget(Position from, ActorAction action)
    {
        var move = Moves.FirstOrDefault(item => item.Action == action);
        return new Position(from.X + move.X, from.Y + move.Y);
    }

    private static bool IsInside(Observation observation, Position cell) =>
        cell.X >= 0 && cell.X < observation.GridWidth && cell.Y >= 0 && cell.Y < observation.GridHeight;

    private static List<Position> FindActors(Observation observation, GridObjectKind kind) =>
    [
        .. observation.VisibleCells
            .Where(cell => cell.Objects.Any(item => item.Kind == kind && item.Id != observation.ActorId))
            .Select(cell => cell.Position),
    ];

    private static int Distance(Position one, Position other) => Math.Max(Math.Abs(one.X - other.X), Math.Abs(one.Y - other.Y));

    /// <summary>Spec 0014, requirement 10.</summary>
    /// <param name="random">Gives the next random action of this actor.</param>
    private sealed class ChaserBySpec(int speed, Func<Observation, Task<ActorAction>> random, Action<string> count)
    {
        private readonly HashSet<Position> blocks = [];
        private readonly List<Position> blockedInTurn = [];
        private Position? exit;
        private Position? lastSeen;
        private Position? tried;

        public async Task<ActorAction> DecideAsync(Observation observation)
        {
            foreach (var cell in observation.VisibleCells)
            {
                exit = cell.Objects.Any(item => item.Kind == GridObjectKind.Exit) ? cell.Position : exit;
                if (cell.Objects.Any(item => item.Kind == GridObjectKind.Block))
                {
                    blocks.Add(cell.Position);
                }
            }

            if (observation.StepsLeftInTurn == speed)
            {
                blockedInTurn.Clear();
            }
            else if (observation.PreviousResult == StepResult.Blocked)
            {
                blockedInTurn.Add(tried!.Value);
                if (IsInside(observation, tried.Value) && observation.VisibleCells.All(cell => cell.Position != tried))
                {
                    count("chaser: blocked by nothing visible");
                }
            }

            var enemies = FindActors(observation, GridObjectKind.Enemy);
            var action = Chase() ?? await DrawAsync();
            tried = GetTarget(observation.Position, action);
            return action;

            bool IsOpen(Position cell) => IsInside(observation, cell) && !blocks.Contains(cell) && cell != exit
                && !enemies.Contains(cell) && !blockedInTurn.Contains(cell);

            ActorAction? Chase()
            {
                if (FindActors(observation, GridObjectKind.Actor) is [var hero])
                {
                    lastSeen = hero;
                    var step = GoTo(observation.Position, hero, IsOpen);
                    count(step is null ? "chaser 1: hero visible without a way" : "chaser 1: hero visible");
                    return step;
                }

                if (lastSeen is not { } place)
                {
                    return null;
                }

                var next = GoTo(observation.Position, place, IsOpen);
                lastSeen = next is null ? null : lastSeen;
                count(next is null ? "chaser 2: place forgotten" : "chaser 2: last place");
                return next;
            }

            Task<ActorAction> DrawAsync()
            {
                count("chaser 3: random");
                return random(observation);
            }
        }
    }

    /// <summary>Spec 0012, requirements 2 to 5, with spec 0014, requirement 11.</summary>
    private sealed class GoRightBySpec(long seed, ActorId actor, Action<string> count)
    {
        /// <summary>For every known cell whether it is free.</summary>
        private readonly Dictionary<Position, bool> known = [];

        private bool isUp = new Pcg32((ulong)seed, (ulong)actor.Value).Next(2) == 0;
        private Position? exit;
        private Position? target;
        private Position? tried;

        public ActorAction Decide(Observation observation)
        {
            var here = observation.Position;
            if (observation.PreviousResult == StepResult.Blocked && IsInside(observation, tried!.Value))
            {
                known[tried.Value] = false;
            }

            foreach (var cell in observation.VisibleCells)
            {
                exit = cell.Objects.Any(item => item.Kind == GridObjectKind.Exit) ? cell.Position : exit;
                known[cell.Position] = cell.Objects.All(item => item.Kind != GridObjectKind.Block);
            }

            known[here] = true;
            var enemies = FindActors(observation, GridObjectKind.Enemy);
            var action = Choose();
            tried = action == ActorAction.Stay ? null : GetTarget(here, action);
            return action;

            bool IsFree(Position cell) => known.GetValueOrDefault(cell);

            bool IsInZone(Position cell) => enemies.Any(enemy => Distance(enemy, cell) <= 2);

            ActorAction Choose()
            {
                if (enemies.Count > 0 && exit is { } near
                    && FindMoves([here], cell => IsFree(cell) && !enemies.Contains(cell)).TryGetValue(near, out var moves)
                    && moves <= observation.StepsLeftInTurn)
                {
                    count("goright 1: exit in this turn");
                    return GoTo(here, near, cell => IsFree(cell) && !enemies.Contains(cell))!.Value;
                }

                if (!IsInZone(here) && Search() is { } found)
                {
                    count(enemies.Count == 0 ? "goright 0: no enemy" : "goright 2: around");
                    return found;
                }

                Assert.IsNotEmpty(enemies);
                count(IsInZone(here) ? "goright 3: retreat in the zone" : "goright 3: retreat without a way");
                var ways = FindMoves(enemies, IsFree);
                return new[] { (Action: ActorAction.Stay, Cell: here) }
                    .Concat(Moves.Select(move => (move.Action, Cell: GetTarget(here, move.Action))))
                    .Where(item => IsFree(item.Cell) && !enemies.Contains(item.Cell))
                    .OrderByDescending(item => ways.GetValueOrDefault(item.Cell, int.MaxValue))
                    .First().Action;
            }

            ActorAction? Search()
            {
                bool IsOpenWay(Position cell) => IsFree(cell) && !IsInZone(cell);
                var moves = FindMoves([here], IsOpenWay);
                if (exit is { } seen && moves.ContainsKey(seen))
                {
                    return GoTo(here, seen, IsOpenWay);
                }

                var open = moves.Keys.Where(cell => Neighbours(cell).Any(IsTryable)).ToList();
                if (open.Count == 0)
                {
                    return null;
                }

                var right = open.Max(cell => cell.X);
                if (target is not { } kept || !open.Contains(kept) || kept.X < right)
                {
                    open.RemoveAll(cell => cell.X < right);
                    if (right == observation.GridWidth - 1 && here.X == right)
                    {
                        var onSide = open.Where(cell => isUp ? cell.Y >= here.Y : cell.Y <= here.Y).ToList();
                        isUp = onSide.Count > 0 ? isUp : !isUp;
                        open = onSide.Count > 0 ? onSide : open;
                    }

                    target = open.OrderBy(cell => moves[cell]).ThenBy(cell => isUp ? -cell.Y : cell.Y).First();
                }

                if (target != here)
                {
                    return GoTo(here, target.Value, IsOpenWay);
                }

                return Moves.Where(move => IsTryable(GetTarget(here, move.Action)))
                    .OrderByDescending(move => move.X).ThenByDescending(move => isUp ? move.Y : -move.Y).First().Action;
            }

            bool IsTryable(Position cell) => IsInside(observation, cell) && !known.ContainsKey(cell) && !IsInZone(cell);

            static IEnumerable<Position> Neighbours(Position cell) => Moves.Select(move => GetTarget(cell, move.Action));
        }
    }

    /// <summary>The real session. Every one of its decisions is compared with that of the rules.</summary>
    private sealed class Compared(IDecisionService brain, IDictionary<string, int> rules, string name)
        : IDecisionService, IEpisodeDecisions
    {
        private readonly Dictionary<ActorId, Func<Observation, Task<ActorAction>>> expected = [];
        private IEpisodeDecisions? session;
        private int step;

        public IEpisodeDecisions StartEpisode(DecisionSetup setup)
        {
            session = brain.StartEpisode(setup);
            foreach (var actor in setup.Actors)
            {
                // The same sequence of random numbers, which only this one uses.
                var random = brain.StartEpisode(new DecisionSetup(setup.Seed, [actor with { Brain = BrainKind.Random }]));
                expected.Add(actor.Id, actor.Brain switch
                {
                    BrainKind.Chaser => new ChaserBySpec(actor.Speed, DrawAsync, Count).DecideAsync,
                    BrainKind.GoRight => new GoRightBySpec(setup.Seed, actor.Id, Count) is var rules
                        ? observation => Task.FromResult(rules.Decide(observation))
                        : null!,
                    _ => DrawAsync,
                });

                async Task<ActorAction> DrawAsync(Observation observation) =>
                    (await random.DecideAsync([observation], CancellationToken.None)).Single().Action;
            }

            return this;
        }

        public async ValueTask<IReadOnlyList<ActorDecision>> DecideAsync(
            IReadOnlyList<Observation> observations, CancellationToken cancellationToken)
        {
            step++;
            var observation = observations.Single();
            var decisions = await session!.DecideAsync(observations, cancellationToken);
            Assert.AreEqual(
                new ActorDecision(observation.ActorId, await expected[observation.ActorId](observation)),
                decisions.Single(),
                $"{name}, step {step}, at {observation.Position}");
            return decisions;
        }

        private void Count(string rule) => rules[rule] = (rules.TryGetValue(rule, out var number) ? number : 0) + 1;
    }

    private sealed class NoListener : IEpisodeListener
    {
        public ValueTask OnStartedAsync(WorldState initialState) => ValueTask.CompletedTask;

        public ValueTask OnStepAsync(EpisodeStep episodeStep) => ValueTask.CompletedTask;
    }
}
