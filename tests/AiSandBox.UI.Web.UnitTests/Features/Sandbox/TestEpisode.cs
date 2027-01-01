using AiSandBox.Api.Dtos;

namespace AiSandBox.UI.Web.UnitTests.Features.Sandbox;

/// <summary>
/// An episode as Host answers with it: actor 1 walks at random in a small map with a block and the exit. The map after a step
/// is calculated from the steps here, not with code of the UI. There can be enemies with the ids 5, 6, 7..., which walk the same
/// way and go through each other and through the actor.
/// </summary>
internal sealed class TestEpisode
{
    public const int Width = 6;
    public const int Height = 5;

    private static readonly PositionDto Exit = new(5, 4);
    private static readonly PositionDto Block = new(2, 2);

    private const int FirstEnemy = 5;

    /// <summary>Of all actors after each step, the hero first.</summary>
    private readonly List<PositionDto[]> cells;

    /// <param name="steps">The length, over all actors.</param>
    /// <param name="speed">The most steps of an actor in a turn.</param>
    /// <param name="enemies">Their number.</param>
    public TestEpisode(int steps, int speed = 3, int enemies = 0)
    {
        cells = [[new(0, 0), .. Enumerable.Range(0, enemies).Select(index => new PositionDto(index % Width, 3))]];
        var random = new Random(steps);
        var turn = 1;
        var inTurn = 0;
        var actor = 0;
        for (var number = 1; number <= steps; number++)
        {
            var from = cells[^1][actor];
            var id = actor == 0 ? 1 : FirstEnemy + actor - 1;
            var (action, dx, dy) = random.Next(9) switch
            {
                0 => ("up", 0, 1),
                1 => ("down", 0, -1),
                2 => ("left", -1, 0),
                3 => ("right", 1, 0),
                4 => ("up-left", -1, 1),
                5 => ("up-right", 1, 1),
                6 => ("down-left", -1, -1),
                7 => ("down-right", 1, -1),
                _ => ("stay", 0, 0),
            };
            var to = new PositionDto(from.X + dx, from.Y + dy);
            var isFree = to.X is >= 0 and < Width && to.Y is >= 0 and < Height && to != Block && to != Exit;
            var result = action == "stay" ? "stayed" : isFree ? "moved" : "blocked";
            IReadOnlyList<ObjectShiftDto> changes = result == "moved" ? [new ObjectShiftDto(id, from, to)] : [];
            PositionDto[] after = [.. cells[^1]];
            after[actor] = result == "moved" ? to : from;
            cells.Add(after);
            Steps.Add(new ViewedStepDto(
                number, turn, id, from, action, result, changes, GetVisible(number), GetNewlySeen(number), GetEnemyView(number)));
            if (++inTurn == speed || action == "stay")
            {
                actor = (actor + 1) % after.Length;
                turn += actor == 0 ? 1 : 0;
                inTurn = 0;
            }
        }
    }

    public List<ViewedStepDto> Steps { get; } = [];

    public PositionDto GetCellAfter(int step) => cells[step][0];

    /// <param name="number">From 1.</param>
    /// <param name="step">After this one.</param>
    public PositionDto GetEnemyAfter(int number, int step) => cells[step][number];

    /// <summary>
    /// What the actor sees after a step. Not a real field of view: it is another cell after each step, also after a blocked
    /// one, so that the cells of a wrong step are always noticed.
    /// </summary>
    public static IReadOnlyList<CellRunDto> GetVisible(int step)
    {
        var (y, x) = Math.DivRem(step % (Width * Height), Width);
        return [new CellRunDto(y, x, x)];
    }

    /// <summary>What the enemies see after a step: two cells of its own for each step, and the hero in every third one.</summary>
    public EnemyViewDto? GetEnemyView(int step) => cells[0].Length == 1
        ? null
        : new EnemyViewDto([.. GetVisible(step + 4), .. GetVisible(step + 11)], SeesWholeMap: false, SeesHero: step % 3 == 0);

    /// <summary>All cells of <see cref="GetVisible"/> up to a step: row by row, until every cell was seen.</summary>
    public static IReadOnlyList<CellRunDto> GetExplored(int step)
    {
        var count = Math.Min(step + 1, Width * Height);
        return
        [
            .. from y in Enumerable.Range(0, Height)
               where count > y * Width
               select new CellRunDto(y, 0, Math.Min(Width, count - (y * Width)) - 1),
        ];
    }

    public ViewedMapDto GetMap(int step) => new(
        Width,
        Height,
        [
            Create(3, "block", Block),
            Create(2, "exit", Exit),
            // Not in the order of their numbers.
            .. cells[step].Skip(1).Select((cell, index) => Create(FirstEnemy + index, "enemy", cell)).Reverse(),
            Create(1, "actor", cells[step][0]),
        ],
        GetVisible(step),
        GetExplored(step),
        GetEnemyView(step),
        [
            new(1, ActorSides.Hero, Number: null, HasModel: false),
            .. cells[step].Skip(1).Select((_, index) => new ViewedActorDto(FirstEnemy + index, ActorSides.Enemy, index + 1, HasModel: false)),
        ]);

    /// <param name="from">The first step.</param>
    /// <param name="take">The most steps.</param>
    /// <param name="total">The steps that Host has played, all by default.</param>
    public PagedListDto<ViewedStepDto> GetSteps(int from, int take, int? total = null)
    {
        var played = Steps.Take(total ?? Steps.Count).ToList();
        return new PagedListDto<ViewedStepDto>([.. played.Skip(from - 1).Take(take)], played.Count);
    }

    /// <summary>The last steps of the hero before a number.</summary>
    public PagedListDto<ViewedStepDto> GetHeroSteps(int before, int take, int? total = null)
    {
        var played = Steps.Take(total ?? Steps.Count).ToList();
        return new PagedListDto<ViewedStepDto>(
            [.. played.Where(step => step.Actor == 1 && step.Number < before).TakeLast(take)], played.Count);
    }

    private static IReadOnlyList<CellRunDto> GetNewlySeen(int step) => step < Width * Height ? GetVisible(step) : [];

    private static MapObjectDto Create(int id, string kind, PositionDto cell) =>
        new() { Id = id, Kind = kind, X = cell.X, Y = cell.Y };
}
