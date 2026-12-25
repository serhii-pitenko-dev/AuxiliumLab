using AiSandBox.Decision.Application;
using AiSandBox.SharedKernel;
using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Decision.UnitTests;

/// <summary>
/// Spec 0012, AC-6: two actors with GoRight and one with Random in one session, each on a map of its own. Every call has
/// some of them in a random order. Each must decide as it does in a session of its own.
/// </summary>
[TestClass]
public sealed class SessionWithSeveralBrainsTests
{
    private const int Scenarios = 300;
    private const int Calls = 150;

    private static readonly ActorSetup[] Actors =
    [
        new(new ActorId(1), ActorSide.Hero, BrainKind.GoRight),
        new(new ActorId(2), ActorSide.Hero, BrainKind.Random),
        new(new ActorId(3), ActorSide.Hero, BrainKind.GoRight),
    ];

    public required TestContext TestContext { get; init; }

    [TestMethod]
    public async Task EveryActorDecidesAsItWouldAlone()
    {
        // One service for all sessions: a new one must have nothing of an earlier one.
        var service = new DecisionService();
        var (partial, reordered, separated) = (0, 0, 0);
        for (var scenario = 1; scenario <= Scenarios; scenario++)
        {
            // Every scenario runs twice in a row on the same maps, so what is kept from the first time would change the second.
            for (var time = 1; time <= 2; time++)
            {
                await PlayAsync(service, scenario, $"Scenario {scenario}, time {time}");
            }
        }

        // The three kinds of calls that the criterion names have happened often.
        Assert.IsGreaterThan(1000, partial);
        Assert.IsGreaterThan(1000, reordered);
        Assert.IsGreaterThan(100, separated);

        async Task PlayAsync(DecisionService service, int scenario, string name)
        {
            var random = new Pcg32((ulong)scenario, 99);
            var worlds = Actors.Select(actor => new SmallWorld(actor.Id, random)).ToArray();
            var together = service.StartEpisode(new DecisionSetup(scenario, Actors));
            var alone = Actors
                .Select(actor => new DecisionService().StartEpisode(new DecisionSetup(scenario, [actor])))
                .ToArray();
            var waiting = new bool[Actors.Length];
            for (var call = 1; call <= Calls; call++)
            {
                var order = Enumerable.Range(0, Actors.Length)
                    .Where(index => !worlds[index].IsOver && random.Next(3) > 0)
                    .OrderBy(_ => random.Next())
                    .ToArray();
                Observation[] observations = [.. order.Select(index => worlds[index].Observe())];

                var decisions = await together.DecideAsync(observations, TestContext.CancellationToken);

                Assert.HasCount(order.Length, decisions, name);
                partial += order.Length is 1 or 2 ? 1 : 0;
                reordered += order.Zip(order.Skip(1)).Any(pair => pair.First > pair.Second) ? 1 : 0;
                for (var place = 0; place < order.Length; place++)
                {
                    var index = order[place];
                    var expected = await alone[index].DecideAsync([observations[place]], TestContext.CancellationToken);
                    Assert.AreEqual(expected.Single(), decisions[place], $"{name}, call {call}, actor {index + 1}");
                    separated += waiting[index] ? 1 : 0;
                    waiting[index] = false;
                    worlds[index].Apply(decisions[place].Action);
                }

                // A blocked GoRight actor that is not in the next call, while the other GoRight actor decides.
                for (var index = 0; index < Actors.Length; index += 2)
                {
                    waiting[index] |= !order.Contains(index) && order.Contains(2 - index) && worlds[index].IsBlocked;
                }
            }
        }
    }

    /// <summary>A map with walls for one actor, which sees its own cell and with some maps the cells around it.</summary>
    private sealed class SmallWorld
    {
        private const int Width = 7;
        private const int Height = 6;

        private readonly ActorId actor;
        private readonly HashSet<Position> blocks = [];
        private readonly Position exit;
        private readonly int radius;
        private Position position;
        private StepResult? previous;

        public SmallWorld(ActorId actor, Pcg32 random)
        {
            this.actor = actor;
            position = new Position((int)random.Next(2), (int)random.Next(Height));
            exit = new Position(Width - 1, (int)random.Next(Height));
            radius = (int)random.Next(2);
            for (var index = 0; index < 13; index++)
            {
                var cell = new Position((int)random.Next(Width), (int)random.Next(Height));
                if (cell != position && cell != exit)
                {
                    blocks.Add(cell);
                }
            }
        }

        public bool IsOver => position == exit;

        public bool IsBlocked => previous == StepResult.Blocked;

        public Observation Observe()
        {
            var cells =
                from y in Enumerable.Range(position.Y - radius, (2 * radius) + 1)
                from x in Enumerable.Range(position.X - radius, (2 * radius) + 1)
                let cell = new Position(x, y)
                where IsInside(cell)
                select new VisibleCell(cell, [.. GetObjects(cell)]);
            return new Observation(actor, position, StepsLeftInTurn: 1, previous, Width, Height, [.. cells]);
        }

        public void Apply(ActorAction action)
        {
            if (action == ActorAction.Stay)
            {
                previous = StepResult.Stayed;
                return;
            }

            var name = action.ToString();
            var target = new Position(
                position.X + (name.EndsWith("Right", StringComparison.Ordinal) ? 1 : name.EndsWith("Left", StringComparison.Ordinal) ? -1 : 0),
                position.Y + (name.StartsWith("Up", StringComparison.Ordinal) ? 1 : name.StartsWith("Down", StringComparison.Ordinal) ? -1 : 0));
            previous = IsInside(target) && !blocks.Contains(target) ? StepResult.Moved : StepResult.Blocked;
            position = previous == StepResult.Moved ? target : position;
        }

        private static bool IsInside(Position cell) => cell.X is >= 0 and < Width && cell.Y is >= 0 and < Height;

        private IEnumerable<VisibleObject> GetObjects(Position cell)
        {
            if (cell == position)
            {
                yield return new VisibleObject(GridObjectKind.Actor, Transparent: true, Passable: false);
            }

            if (cell == exit)
            {
                yield return new VisibleObject(GridObjectKind.Exit, Transparent: true, Passable: true);
            }

            if (blocks.Contains(cell))
            {
                yield return new VisibleObject(GridObjectKind.Block, Transparent: false, Passable: false);
            }
        }
    }
}
