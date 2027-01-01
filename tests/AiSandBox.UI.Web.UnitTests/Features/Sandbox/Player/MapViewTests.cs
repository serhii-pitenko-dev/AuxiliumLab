using AiSandBox.Api.Dtos;
using AiSandBox.UI.Web.Features.Sandbox.Player;
using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor.Interop;
using MudBlazor.Services;

namespace AiSandBox.UI.Web.UnitTests.Features.Sandbox.Player;

/// <summary>Requirement 11 of spec 0005, the map.</summary>
[TestClass]
public sealed class MapViewTests
{
    private static readonly PositionDto Exit = new(3, 2);
    private static readonly Trail OneMove = new([new(0, 1), new(0, 0)], [new Bump(new(0, 0), "left")], new(0, 0));

    [TestMethod]
    public async Task ThingsAreAtTheirCellsWithTheOriginAtTheBottomLeft()
    {
        await using var context = new UiTestContext();
        var map = Render(context, CreateMap(new(0, 0)), OneMove);

        var actor = map.Find(".map-actor");
        Assert.AreEqual("0.5", actor.GetAttribute("cx"));
        Assert.AreEqual("2.5", actor.GetAttribute("cy"));
        var exit = map.Find(".map-exit");
        Assert.AreEqual("3", exit.GetAttribute("x"));
        Assert.AreEqual("0", exit.GetAttribute("y"));
        Assert.StartsWith("M1 1h1v1h-1z", map.Find(".map-block").GetAttribute("d"));
        Assert.HasCount(1, map.FindAll(".map-block"));
        Assert.HasCount(1, map.FindAll(".map-bump"));
        Assert.HasCount(1, map.FindAll(".map-stay"));
    }

    [TestMethod]
    public async Task OnlyLayersThatChangedAreDrawnAgain()
    {
        await using var context = new UiTestContext();
        var state = CreateMap(new(0, 0));
        var map = Render(context, state, OneMove);
        var things = map.FindComponent<MapThings>();
        var actors = map.FindComponent<MapActors>();
        var (thingsBefore, actorsBefore) = (things.RenderCount, actors.RenderCount);

        map.Render(parameters => parameters
            .Add(view => view.Map, state.Move([(1, new(0, 1))], visible: null, explored: null))
            .Add(view => view.Trail, Trail.Empty));

        Assert.AreEqual("1.5", map.Find(".map-actor").GetAttribute("cy"));
        Assert.IsEmpty(map.FindAll(".map-trail"));
        Assert.AreEqual(thingsBefore, things.RenderCount);
        Assert.AreEqual(actorsBefore + 1, actors.RenderCount);
        Assert.AreEqual(1, map.FindComponent<MapFloor>().RenderCount);
        Assert.AreEqual(1, map.FindComponent<MapGrid>().RenderCount);
        Assert.AreEqual(1, map.FindComponent<MapLabels>().RenderCount);
    }

    [TestMethod]
    public async Task CellUnderTheMouseIsNamedWithWhatIsInIt()
    {
        await using var context = new UiTestContext();
        context.Services.AddScoped<IResizeObserverFactory, FixedSizeObserverFactory>();
        var map = Render(context, CreateMap(Exit), Trail.Empty);
        Assert.IsEmpty(map.FindAll(".map-tooltip"));

        await MoveAsync(x: 350, y: 50);
        Assert.AreEqual("(3,2) exit, actor 1", map.Find(".map-tooltip").TextContent);
        await MoveAsync(x: 150, y: 199);
        Assert.AreEqual("(1,1) block", map.Find(".map-tooltip").TextContent);
        await MoveAsync(x: 1, y: 299);
        Assert.AreEqual("(0,0) empty", map.Find(".map-tooltip").TextContent);

        // The actor comes under the mouse, which has not moved.
        map.Render(parameters => parameters
            .Add(view => view.Map, CreateMap(new(0, 0)))
            .Add(view => view.Trail, Trail.Empty));
        Assert.AreEqual("(0,0) actor 1", map.Find(".map-tooltip").TextContent);

        await map.Find(".map-pointer").TriggerEventAsync("onpointerleave", new PointerEventArgs());
        Assert.IsEmpty(map.FindAll(".map-tooltip"));

        Task MoveAsync(double x, double y) => map.Find(".map-pointer")
            .TriggerEventAsync("onpointermove", new PointerEventArgs { OffsetX = x, OffsetY = y });
    }

    [TestMethod]
    public async Task EveryRunOfVisibleCellsIsOneRectangle()
    {
        await using var context = new UiTestContext();
        var map = Render(context, CreateMap(new(0, 0), [new(0, 0, 2), new(2, 1, 1), new(2, 3, 3)]), Trail.Empty);

        Assert.AreEqual("M0 2h3v1h-3zM1 0h1v1h-1zM3 0h1v1h-1z", map.Find(".map-vision").GetAttribute("d"));

        // Nothing of it stays at the next step.
        map.Render(parameters => parameters.Add(view => view.Map, CreateMap(new(0, 1), [new(1, 0, 1)])));
        Assert.AreEqual("M0 1h2v1h-2z", map.FindAll(".map-vision").Single().GetAttribute("d"));

        map.Render(parameters => parameters.Add(view => view.Map, CreateMap(new(0, 1), visible: null)));
        Assert.IsEmpty(map.FindAll(".map-vision"));
    }

    [TestMethod]
    public async Task ExploredCellsAreGreyWhereNothingIsTinted()
    {
        await using var context = new UiTestContext();
        IReadOnlyList<CellRunDto> visible = [new(0, 0, 1)];
        var state = CreateMap(new(0, 0), visible, [new(0, 0, 3), new(2, 1, 1)]);
        var map = Render(context, state, Trail.Empty);
        Assert.AreEqual("M2 2h2v1h-2zM1 0h1v1h-1z", map.Find(".map-explored").GetAttribute("d"));

        // The next step shows nothing new, so the layer is not drawn again.
        var layer = map.FindComponent<MapExplored>();
        var before = layer.RenderCount;
        var next = state.Move([(1, new(1, 0))], visible, state.Explored!.With([new(0, 2, 3)]));
        map.Render(parameters => parameters.Add(view => view.Map, next));
        Assert.AreEqual(before, layer.RenderCount);

        map.Render(parameters => parameters.Add(view => view.IsVisionShown, false));
        Assert.AreEqual("M0 2h4v1h-4zM1 0h1v1h-1z", map.Find(".map-explored").GetAttribute("d"));
        map.Render(parameters => parameters.Add(view => view.IsExploredShown, false));
        Assert.IsEmpty(map.FindAll(".map-explored"));
    }

    /// <summary>The runs are those of the pictures of the spec, and so are the cells that are read back from the drawing.</summary>
    [TestMethod]
    public async Task CellsOfEveryCaseAreDrawnAsInThePicture()
    {
        await using var context = new UiTestContext();
        IRenderedComponent<MapView>? map = null;
        foreach (var vision in VisionCases.All)
        {
            var state = EpisodeMap.From(new(
                vision.Width,
                vision.Height,
                [new MapObjectDto { Id = 1, Kind = "actor", X = vision.Actor.X, Y = vision.Actor.Y }],
                [.. vision.Runs.Select(run => new CellRunDto(run.Y, run.From, run.To))],
                Explored: null,
                EnemyView: null,
                Actors: []));
            if (map is null)
            {
                map = Render(context, state, Trail.Empty);
            }
            else
            {
                map.Render(parameters => parameters.Add(view => view.Map, state));
            }

            var drawn = DrawnVision.Read(map.FindAll(".map-vision").Single());

            Assert.IsTrue(
                DrawnVision.FromPicture(vision.Rows, hidden: "?xe").SetEquals(drawn),
                $"{vision.Name}: {map.Find(".map-vision").GetAttribute("d")}");
        }
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task TooltipNamesACellThatIsNotVisible(bool isVisionShown)
    {
        await using var context = new UiTestContext();
        context.Services.AddScoped<IResizeObserverFactory, FixedSizeObserverFactory>();
        var map = Render(context, CreateMap(new(0, 0), [new(0, 0, 2)]), Trail.Empty);
        map.Render(parameters => parameters.Add(view => view.IsVisionShown, isVisionShown));
        Assert.HasCount(isVisionShown ? 1 : 0, map.FindAll(".map-vision"));

        await MoveAsync(x: 350, y: 50);
        Assert.AreEqual("(3,2) exit, not visible", map.Find(".map-tooltip").TextContent);
        await MoveAsync(x: 350, y: 250);
        Assert.AreEqual("(3,0) empty, not visible", map.Find(".map-tooltip").TextContent);
        await MoveAsync(x: 250, y: 250);
        Assert.AreEqual("(2,0) empty", map.Find(".map-tooltip").TextContent);

        Task MoveAsync(double x, double y) => map.Find(".map-pointer")
            .TriggerEventAsync("onpointermove", new PointerEventArgs { OffsetX = x, OffsetY = y });
    }

    /// <summary>What comes later in the drawing is over what came before.</summary>
    [TestMethod]
    public async Task LayersAreInTheOrderOfTheSpec()
    {
        await using var context = new UiTestContext();
        context.Services.AddScoped<IResizeObserverFactory, FixedSizeObserverFactory>();
        var map = Render(context, CreateMap(Exit, [new(0, 0, 3)], [new(0, 0, 3), new(1, 0, 3)]), OneMove);
        await map.Find(".map-pointer").TriggerEventAsync("onpointermove", new PointerEventArgs { OffsetX = 350, OffsetY = 50 });

        // The actor is on the exit, and over it.
        var (actor, exit) = (map.Find(".map-actor"), map.Find(".map-exit"));
        Assert.AreEqual(("3.5", "0.5"), (actor.GetAttribute("cx"), actor.GetAttribute("cy")));
        Assert.AreEqual(("3", "0"), (exit.GetAttribute("x"), exit.GetAttribute("y")));
        var all = map.FindAll("*").ToList();
        (int First, int Last)[] layers =
        [
            GetPlaces(".map-floor", ".map-floor"), GetPlaces(".map-explored", ".map-explored"),
            GetPlaces(".map-grid", ".map-border"), GetPlaces(".map-block", ".map-exit"),
            GetPlaces(".map-vision", ".map-vision"), GetPlaces(".map-actor", ".map-actor-id"),
            GetPlaces(".map-trail", ".map-stay"), GetPlaces(".map-label", ".map-label"), GetPlaces(".map-tooltip", ".map-tooltip"),
        ];
        var places = layers.SelectMany(layer => new[] { layer.First, layer.Last }).ToList();
        Assert.AreSequenceEqual(places.Order(), places);
        Assert.HasCount(1, map.FindAll("pattern"));

        (int First, int Last) GetPlaces(string first, string last) =>
            (all.FindIndex(item => item.Matches(first)), all.FindLastIndex(item => item.Matches(last)));
    }

    /// <summary>
    /// Spec 0014, requirement 25: grey, then red, then blue, then the actors. A shape besides the color tells the enemies from
    /// the hero, and in one cell with it both are seen.
    /// </summary>
    [TestMethod]
    public async Task EnemiesAndTheirAreaLieBetweenTheGreyAndTheHero()
    {
        await using var context = new UiTestContext();
        var map = Render(context, CreateMapWithEnemies([new(0, 0, 3)]), OneMove);

        Assert.AreEqual("M0 2h4v1h-4z", map.Find(".map-enemy-vision").GetAttribute("d"));
        Assert.AreSequenceEqual(["1", "2"], map.FindAll(".map-enemy-number").Select(number => number.TextContent));
        Assert.IsTrue(map.FindAll(".map-enemy").All(enemy => enemy.LocalName == "rect"));
        var all = map.FindAll("*").ToList();
        string[] layers =
        [
            ".map-explored", ".map-block", ".map-enemy-vision", ".map-vision", ".map-enemy", ".map-actor",
            ".map-trail-casing", ".map-trail",
        ];
        var places = layers.Select(layer => all.FindIndex(item => item.Matches(layer))).ToList();
        Assert.DoesNotContain(-1, places);
        Assert.AreSequenceEqual(places.Order(), places);
    }

    /// <summary>A step has lists of its own, also when they are equal: only what has changed is drawn again.</summary>
    [TestMethod]
    public async Task StepOfOneEnemyDrawsOnlyTheEnemiesAgain()
    {
        await using var context = new UiTestContext();
        var state = CreateMapWithEnemies([new(0, 0, 3)]);
        var map = Render(context, state, Trail.Empty);
        int[] before = [.. GetCounts()];

        map.Render(parameters => parameters.Add(view => view.Map, state.Move(
            [(9, new(2, 2))], [new(0, 0, 1)], state.Explored, new EnemyViewDto([new(0, 0, 3)], false, false))));

        Assert.AreSequenceEqual(new[] { before[0] + 1, before[1], before[2], before[3], before[4], before[5] }, GetCounts());
        Assert.AreEqual("2.14", map.FindAll(".map-enemy")[1].GetAttribute("x"));

        IEnumerable<int> GetCounts() =>
        [
            map.FindComponent<MapEnemies>().RenderCount, map.FindComponent<MapActors>().RenderCount,
            map.FindComponent<MapEnemyVision>().RenderCount, map.FindComponent<MapVision>().RenderCount,
            map.FindComponent<MapExplored>().RenderCount, map.FindComponent<MapThings>().RenderCount,
        ];
    }

    [TestMethod]
    public async Task TooltipSaysWhoIsThereAndWhoSeesTheCell()
    {
        await using var context = new UiTestContext();
        var map = CreateMapWithEnemies([new(2, 0, 3), new(0, 0, 0)]);

        Assert.AreEqual("(0,0) hero, seen by an enemy", MapTexts.GetCell(new(0, 0), map));
        Assert.AreEqual("(0,2) enemy 2, not visible to the hero, seen by an enemy", MapTexts.GetCell(new(0, 2), map));
        Assert.AreEqual("(1,0) empty", MapTexts.GetCell(new(1, 0), map));
        Assert.AreEqual("(2,1) empty, not visible to the hero", MapTexts.GetCell(new(2, 1), map));
    }

    /// <summary>
    /// AC-20: the red cells are the union of what the enemies see, the blue ones those of the hero, for any two areas. Here all
    /// see in a circle; the union is made of single cells, and Host gives it as runs.
    /// </summary>
    [TestMethod]
    public async Task EachAreaIsDrawnWithExactlyItsCellsWhereverTheyOverlap()
    {
        const int width = 20;
        const int height = 14;
        await using var context = new UiTestContext();
        var random = new Random(3);
        var overlaps = 0;
        for (var round = 0; round < 60; round++)
        {
            var (hero, enemies) = (Pick(), Enumerable.Range(0, random.Next(1, 7)).Select(_ => Pick()).ToList());
            var (blue, red) = (Look(hero, 5).ToHashSet(), enemies.SelectMany(enemy => Look(enemy, round % 5)).ToHashSet());
            overlaps += blue.Overlaps(red) ? 1 : 0;

            var map = Render(context, EpisodeMap.From(new(
                width,
                height,
                [
                    new MapObjectDto { Id = 1, Kind = "actor", X = hero.X, Y = hero.Y },
                    new MapObjectDto { Id = 2, Kind = "exit", X = 0, Y = 0 },
                    .. enemies.Select((cell, index) => new MapObjectDto { Id = 3 + index, Kind = "enemy", X = cell.X, Y = cell.Y }),
                ],
                ToRuns(blue),
                ToRuns(blue),
                new EnemyViewDto(ToRuns(red), SeesWholeMap: false, SeesHero: red.Contains(hero)),
                Actors: [])), Trail.Empty);

            AssertIsDrawn(map.Find(".map-vision"), blue);
            AssertIsDrawn(map.Find(".map-enemy-vision"), red);
        }

        Assert.IsGreaterThan(20, overlaps);

        PositionDto Pick() => new(random.Next(width), random.Next(height));

        static IEnumerable<PositionDto> Look(PositionDto center, int radius) =>
            from x in Enumerable.Range(0, width)
            from y in Enumerable.Range(0, height)
            where ((x - center.X) * (x - center.X)) + ((y - center.Y) * (y - center.Y)) <= radius * radius
            select new PositionDto(x, y);

        static void AssertIsDrawn(IElement layer, HashSet<PositionDto> cells) => Assert.IsTrue(
            DrawnVision.Read(layer).SetEquals(cells.Select(cell => (height - 1 - cell.Y, cell.X))));
    }

    /// <summary>Requirement 25: an area that covers the map only by its size has a tint, also with one enemy.</summary>
    [TestMethod]
    public async Task AreaThatCoversASmallMapIsTinted()
    {
        await using var context = new UiTestContext();
        CellRunDto[] everything = [new(0, 0, 3), new(1, 0, 3), new(2, 0, 3)];
        var map = Render(context, EpisodeMap.From(new(
            4,
            3,
            [
                new MapObjectDto { Id = 1, Kind = "actor", X = 0, Y = 0 },
                new MapObjectDto { Id = 2, Kind = "exit", X = Exit.X, Y = Exit.Y },
                new MapObjectDto { Id = 3, Kind = "enemy", X = 2, Y = 1 },
            ],
            everything,
            everything,
            new EnemyViewDto(everything, SeesWholeMap: false, SeesHero: true),
            Actors: [])), Trail.Empty);

        foreach (var layer in new[] { ".map-vision", ".map-enemy-vision" })
        {
            Assert.HasCount(12, DrawnVision.Read(map.Find(layer)), layer);
        }
    }

    /// <summary>Spec 0023, requirement 15: over the areas and under the actors, and drawn again only when this actor has moved.</summary>
    [TestMethod]
    public async Task RingIsAroundTheChosenActorAlsoWhereTheHeroDoesNotSeeIt()
    {
        await using var context = new UiTestContext();
        var state = CreateMapWithEnemies([new(0, 0, 3)]);
        var map = Render(context, state, OneMove);
        Assert.IsEmpty(map.FindAll(".map-highlight"));

        // The hero sees only two cells below; enemy 2 is in the upper left corner.
        map.Render(parameters => parameters.Add(view => view.ChosenActor, ActorChoice.Enemy(2)));
        AssertRing("0.5", "0.5");
        var all = map.FindAll("*").ToList();
        string[] layers = [".map-enemy-vision", ".map-vision", ".map-highlight", ".map-enemy", ".map-actor", ".map-trail"];
        var places = layers.Select(layer => all.FindIndex(item => item.Matches(layer))).ToList();
        Assert.DoesNotContain(-1, places);
        Assert.AreSequenceEqual(places.Order(), places);

        var ring = map.FindComponent<MapHighlight>();
        var before = ring.RenderCount;
        state = state.Move([(4, new(3, 1))], state.Visible, state.Explored, state.EnemyView);
        map.Render(parameters => parameters.Add(view => view.Map, state));
        Assert.AreEqual(before, ring.RenderCount);
        state = state.Move([(9, new(1, 2))], state.Visible, state.Explored, state.EnemyView);
        map.Render(parameters => parameters.Add(view => view.Map, state));
        AssertRing("1.5", "0.5");

        map.Render(parameters => parameters.Add(view => view.ChosenActor, ActorChoice.Hero));
        AssertRing("0.5", "2.5");
        map.Render(parameters => parameters.Add(view => view.ChosenActor, ActorChoice.All));
        Assert.IsEmpty(map.FindAll(".map-highlight"));

        void AssertRing(string x, string y)
        {
            var drawn = map.FindAll(".map-highlight").Single();
            Assert.AreEqual((x, y), (drawn.GetAttribute("cx"), drawn.GetAttribute("cy")));
        }
    }

    [TestMethod]
    [DataRow(2, 1)]
    [DataRow(10, 10)]
    [DataRow(150, 100)]
    public void RingIsOutsideOfTheCornersOfAnEnemyAtEverySize(int width, int height)
    {
        var geometry = new MapGeometry(width, height);
        var corner = Math.Sqrt(2) * geometry.EnemySize / 2;
        Assert.IsGreaterThan(corner, geometry.HighlightRadius - (geometry.HighlightWidth / 2));
    }

    /// <summary>The position is that of the release, which has parts of a pixel: a cell here has 2.67 x 3 pixels.</summary>
    [TestMethod]
    public async Task ClickChoosesTheActorOfTheCellAndTheEnemyWhenItHasCaughtTheHero()
    {
        await using var context = new UiTestContext();
        context.Services.AddScoped<IResizeObserverFactory, FixedSizeObserverFactory>();
        var clicked = new List<ActorChoice>();
        var state = EpisodeMap.From(new(
            150,
            100,
            [
                new MapObjectDto { Id = 1, Kind = "actor", X = 70, Y = 40 },
                new MapObjectDto { Id = 2, Kind = "exit", X = 149, Y = 0 },
                new MapObjectDto { Id = 5, Kind = "enemy", X = 72, Y = 40 },
                new MapObjectDto { Id = 8, Kind = "enemy", X = 149, Y = 99 },
            ],
            Visible: [new(40, 70, 70)],
            Explored: [new(40, 70, 70)],
            new EnemyViewDto([], SeesWholeMap: false, SeesHero: false),
            Actors: []));
        var map = context.Render<MapView>(parameters => parameters
            .Add(view => view.Map, state).Add(view => view.Trail, Trail.Empty)
            .Add(view => view.ActorClicked, clicked.Add));
        var pointer = map.FindComponent<MapPointer>();
        var before = pointer.RenderCount;

        await ClickAsync(70, 40);
        await ClickAsync(71, 40);
        await ClickAsync(72, 40);
        await ClickAsync(149, 0);
        await ClickAsync(149, 99);
        Assert.AreSequenceEqual([ActorChoice.Hero, ActorChoice.Enemy(1), ActorChoice.Enemy(2)], clicked);
        Assert.AreEqual(before, pointer.RenderCount);

        map.Render(parameters => parameters.Add(
            view => view.Map, state.Move([(8, new(70, 40))], state.Visible, state.Explored, state.EnemyView)));
        await ClickAsync(70, 40);
        Assert.AreEqual(ActorChoice.Enemy(2), clicked[^1]);

        // At the far end of the cell, where whole pixels can belong to the one before.
        async Task ClickAsync(int x, int y)
        {
            var element = map.Find(".map-pointer");
            await element.TriggerEventAsync("onpointerup", new PointerEventArgs
            {
                OffsetX = (x + 0.02) * 400 / 150, OffsetY = (99 - y + 0.02) * 3,
            });
            await element.TriggerEventAsync("onpointerleave", new PointerEventArgs());
            await element.ClickAsync();
        }
    }

    private static List<CellRunDto> ToRuns(HashSet<PositionDto> cells)
    {
        var runs = new List<CellRunDto>();
        foreach (var cell in cells.OrderBy(cell => cell.Y).ThenBy(cell => cell.X))
        {
            if (runs.Count > 0 && runs[^1].Y == cell.Y && runs[^1].To == cell.X - 1)
            {
                runs[^1] = runs[^1] with { To = cell.X };
            }
            else
            {
                runs.Add(new(cell.Y, cell.X, cell.X));
            }
        }

        return runs;
    }

    private static EpisodeMap CreateMapWithEnemies(IReadOnlyList<CellRunDto> seenByEnemies) => EpisodeMap.From(new(
        4,
        3,
        [
            new MapObjectDto { Id = 9, Kind = "enemy", X = 0, Y = 2 },
            new MapObjectDto { Id = 1, Kind = "actor", X = 0, Y = 0 },
            new MapObjectDto { Id = 2, Kind = "exit", X = Exit.X, Y = Exit.Y },
            new MapObjectDto { Id = 3, Kind = "block", X = 1, Y = 1 },
            new MapObjectDto { Id = 4, Kind = "enemy", X = 3, Y = 0 },
        ],
        [new(0, 0, 1)],
        [new(0, 0, 3)],
        new EnemyViewDto(seenByEnemies, SeesWholeMap: false, SeesHero: true),
        Actors: []));

    private static IRenderedComponent<MapView> Render(UiTestContext context, EpisodeMap map, Trail trail) =>
        context.Render<MapView>(parameters => parameters.Add(view => view.Map, map).Add(view => view.Trail, trail));

    private static EpisodeMap CreateMap(
        PositionDto actor,
        IReadOnlyList<CellRunDto>? visible = null,
        IReadOnlyList<CellRunDto>? explored = null) => EpisodeMap.From(new(
        4,
        3,
        [
            new MapObjectDto { Id = 1, Kind = "actor", X = actor.X, Y = actor.Y },
            new MapObjectDto { Id = 2, Kind = "exit", X = Exit.X, Y = Exit.Y },
            new MapObjectDto { Id = 3, Kind = "block", X = 1, Y = 1 },
        ],
        visible,
        explored,
        EnemyView: null,
        Actors: []));

    /// <summary>Every element is 400 x 300 pixels.</summary>
    internal sealed class FixedSizeObserverFactory : IResizeObserverFactory
    {
        public IResizeObserver Create() => new FixedSizeObserver();

        public IResizeObserver Create(ResizeObserverOptions options) => new FixedSizeObserver();
    }

    internal sealed class FixedSizeObserver : IResizeObserver
    {
        private static readonly BoundingClientRect Size = new() { Width = 400, Height = 300 };

        public event SizeChanged? OnResized
        {
            add { }
            remove { }
        }

        public Task<BoundingClientRect?> Observe(ElementReference element) => Task.FromResult<BoundingClientRect?>(Size);

        public Task<IEnumerable<BoundingClientRect>> Observe(IEnumerable<ElementReference> elements) =>
            Task.FromResult<IEnumerable<BoundingClientRect>>([]);

        public Task Unobserve(ElementReference element) => Task.CompletedTask;

        public bool IsElementObserved(ElementReference reference) => true;

        public BoundingClientRect? GetSizeInfo(ElementReference reference) => Size;

        public double GetHeight(ElementReference reference) => Size.Height;

        public double GetWidth(ElementReference reference) => Size.Width;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
