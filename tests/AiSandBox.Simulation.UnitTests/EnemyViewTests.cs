using AiSandBox.SharedKernel;
using AiSandBox.Simulation.Contracts;
using AiSandBox.Simulation.Domain;

namespace AiSandBox.Simulation.UnitTests;

/// <summary>The steps of an episode with enemies as they are read: whose steps, and what the hero and the enemies see.</summary>
[TestClass]
public sealed class EnemyViewTests
{
    private const int HeroRadius = 4;
    private const int EnemyRadius = 3;

    public required TestContext TestContext { get; init; }

    /// <summary>Pages begin and end at any step, also in the middle of a turn. The views are found without the engine.</summary>
    [TestMethod]
    public async Task EveryPageAndStateHasTheViewsOfItsSteps()
    {
        var random = new Random(4);
        var all = 0;
        for (var seed = 1; seed <= 10; seed++)
        {
            var listener = await WanderAsync(seed);
            var viewed = View(listener, HeroRadius, EnemyRadius);
            var expected = FindViews(listener);
            all += viewed.Total;
            for (var step = 0; step <= viewed.Total; step++)
            {
                var state = viewed.FindStateAfter(step)!;
                Assert.AreEqual(expected[step], Describe(state.Visible, state.EnemyView), $"Seed {seed}, state {step}");
            }

            for (var round = 0; round < 30; round++)
            {
                var range = new StepRange
                {
                    From = random.Next(1, viewed.Total + 1),
                    Before = random.Next(2) == 0 ? null : random.Next(1, viewed.Total + 3),
                    Take = random.Next(1, 40),
                    OnlyHero = random.Next(2) == 0,
                };
                var page = viewed.GetSteps(range);

                var wanted = listener.Steps.Where(step => !range.OnlyHero || step.ActorId.Value == 1).Select(step => step.Number);
                int[] numbers = range.Before is { } before
                    ? [.. wanted.Where(number => number < before).TakeLast(range.Take)]
                    : [.. wanted.Where(number => number >= range.From).Take(range.Take)];
                Assert.AreEqual(viewed.Total, page.Total);
                Assert.AreSequenceEqual(numbers, page.Items.Select(step => step.Number), $"{range}");
                foreach (var step in page.Items)
                {
                    Assert.AreEqual(
                        expected[step.Number], Describe(step.Visible, step.EnemyView), $"Seed {seed}, step {step.Number} of {range}");
                }
            }
        }

        Assert.IsGreaterThan(300, all);
    }

    [TestMethod]
    public async Task OnlyTheHeroExplores()
    {
        var listener = await WanderAsync(seed: 1);
        var viewed = View(listener, HeroRadius, EnemyRadius);
        var seen = GetCells(viewed.FindStateAfter(0)!.Visible!).ToHashSet();

        foreach (var step in viewed.GetSteps(1, viewed.Total).Items)
        {
            var added = GetCells(step.Visible!).Where(seen.Add).ToHashSet();
            Assert.IsTrue(added.SetEquals(GetCells(step.NewlySeen!)), $"Step {step.Number}");
            Assert.IsTrue(step.ActorId.Value == 1 || step.NewlySeen!.Count == 0);
            Assert.IsTrue(seen.SetEquals(GetCells(viewed.FindStateAfter(step.Number)!.Explored!)), $"State {step.Number}");
        }

        // Only the steps of the hero, from the middle on.
        var page = viewed.GetSteps(new StepRange { From = viewed.Total / 2, OnlyHero = true });
        Assert.IsNotEmpty(page.Items);
        foreach (var step in page.Items)
        {
            Assert.AreSequenceEqual(viewed.GetSteps(step.Number, 1).Items.Single().NewlySeen, step.NewlySeen);
        }
    }

    [TestMethod]
    public void EnemiesThatSeeTheWholeMapSeeTheHeroBehindABlock()
    {
        var world = TextWorld.Parse("A#1/..E");

        Assert.AreEqual((0, true, true), Get(EpisodeLimits.WholeMapVision));
        var (cells, seesWholeMap, seesHero) = Get(radius: 1);
        Assert.IsGreaterThan(0, cells);
        Assert.AreEqual((false, false), (seesWholeMap, seesHero));
        Assert.IsNull(new ViewedEpisode(TextWorld.Parse("A.E"), 5, 5).FindStateAfter(0)!.EnemyView);

        (int Cells, bool SeesWholeMap, bool SeesHero) Get(int radius)
        {
            var view = new ViewedEpisode(world, 5, radius).FindStateAfter(0)!.EnemyView!;
            return (view.Cells.Count, view.SeesWholeMap, view.SeesHero);
        }
    }

    /// <summary>The steps before a page cost no view, and a step costs at most that of its actor.</summary>
    [TestMethod]
    public async Task OnlyTheViewOfTheActorThatHasMovedIsCalculatedAgain()
    {
        var listener = await WanderAsync(seed: 1);
        var steps = View(listener, HeroRadius, EnemyRadius).GetSteps(1, listener.Steps.Count).Items;
        var state = listener.InitialStates.Single();
        var size = new GridSize(state.Width, state.Height);
        ViewedActor[] actors =
        [
            .. state.Objects.Where(item => item.Kind is GridObjectKind.Actor or GridObjectKind.Enemy)
                .OrderBy(item => item.Id)
                .Select(item => new ViewedActor(item.Id, item.Position, HeroRadius)),
        ];
        var views = new ActorViews(size, FieldOfView.FindOpaqueCells(size, state.Objects.Select(GridObject.Create)), actors);
        var half = steps.Count / 2;
        foreach (var step in steps.Take(half))
        {
            views.Apply(step);
        }

        Assert.AreEqual(0, views.CalculatedViews);
        views.GetVisibleToHero();
        views.GetEnemyView();
        Assert.AreEqual(actors.Length, views.CalculatedViews);
        foreach (var step in steps.Skip(half))
        {
            var before = views.CalculatedViews;
            views.Apply(step);
            views.GetVisibleToHero();
            views.GetEnemyView();
            Assert.AreEqual(step.Result == StepResult.Moved ? 1 : 0, views.CalculatedViews - before);
        }
    }

    [TestMethod]
    public void BeforeTheFirstStepIsNothing()
    {
        var viewed = new ViewedEpisode(TextWorld.Parse("A1E"), 5, 5);

        Assert.IsEmpty(viewed.GetSteps(new StepRange { Before = 1 }).Items);
        Assert.IsEmpty(viewed.GetSteps(new StepRange { OnlyHero = true }).Items);
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => viewed.GetSteps(new StepRange { Before = 0 }));
    }

    private static ViewedEpisode View(RecordingListener listener, int heroRadius, int enemyRadius)
    {
        var viewed = new ViewedEpisode(listener.InitialStates.Single(), heroRadius, enemyRadius);
        listener.Steps.ForEach(viewed.Append);
        return viewed;
    }

    /// <summary>By step from 0 on.</summary>
    private static string[] FindViews(RecordingListener listener)
    {
        var state = listener.InitialStates.Single();
        var lines = new LinesOfSight(
            state.Width,
            state.Height,
            state.Objects.Where(item => item.Kind == GridObjectKind.Block).Select(item => item.Position).ToHashSet());
        var known = new Dictionary<Position, HashSet<Position>>();
        var views = new List<string> { DescribeState() };
        foreach (var step in listener.Steps)
        {
            state = TextWorld.Apply(state, step);
            views.Add(DescribeState());
        }

        return [.. views];

        string DescribeState()
        {
            var hero = state.Objects.Single(item => item.Kind == GridObjectKind.Actor).Position;
            var enemies = state.Objects.Where(item => item.Kind == GridObjectKind.Enemy)
                .SelectMany(item => Look(item.Position, EnemyRadius)).ToHashSet();
            return Describe(Look(hero, HeroRadius), enemies, seesWholeMap: false, enemies.Contains(hero));
        }

        IEnumerable<Position> Look(Position from, int radius)
        {
            if (!known.TryGetValue(from, out var all))
            {
                known[from] = all = lines.FindVisible(from);
            }

            return all.Where(cell =>
                ((cell.X - from.X) * (cell.X - from.X)) + ((cell.Y - from.Y) * (cell.Y - from.Y)) <= radius * radius);
        }
    }

    private static string Describe(IReadOnlyList<CellRun>? hero, EnemyView? enemies) =>
        Describe(GetCells(hero!), GetCells(enemies!.Cells), enemies.SeesWholeMap, enemies.SeesHero);

    private static string Describe(IEnumerable<Position> hero, IEnumerable<Position> enemies, bool seesWholeMap, bool seesHero)
    {
        return $"{DescribeCells(hero)} | {DescribeCells(enemies)} | {seesWholeMap} {seesHero}";

        static string DescribeCells(IEnumerable<Position> cells) =>
            string.Join(' ', cells.OrderBy(cell => cell.Y).ThenBy(cell => cell.X).Select(cell => $"{cell.X},{cell.Y}"));
    }

    private static IEnumerable<Position> GetCells(IEnumerable<CellRun> runs) =>
        runs.SelectMany(run => Enumerable.Range(run.From, run.To - run.From + 1).Select(x => new Position(x, run.Y)));

    /// <summary>Everybody goes at random, until the hero is caught, has found the exit or has made 60 turns.</summary>
    private async Task<RecordingListener> WanderAsync(long seed)
    {
        var listener = new RecordingListener();
        var random = new Random((int)seed);
        await Episodes.RunAsync(
            new DelegateDecisionService(observation =>
                new([new ActorDecision(observation.ActorId, (ActorAction)random.Next(1, 10))])),
            new EpisodeSetup
            {
                Seed = seed,
                Map = new MapSettings { Width = 20, Height = 14, EnemyCount = 5 },
                MaxTurns = 60,
                VisionRadius = HeroRadius,
                Enemies = new EnemySettings { VisionRadius = EnemyRadius },
            },
            listener,
            TestContext.CancellationToken);
        return listener;
    }
}
