using AiSandBox.Api.Dtos;

namespace AiSandBox.UI.Web.UnitTests.Features.Sandbox;

/// <summary>
/// An actor that sees new cells up to the end of a long episode, so that the explored cells of a wrong step are noticed at
/// every step. It goes along every second row of the map, to the right and then to the left, and sees its own cell and the four
/// beside it. Of ten steps one is blocked, and one goes back to a cell that it knows. No code of the UI is used.
/// </summary>
internal sealed class LongWayEpisode
{
    public const int Width = 60;
    public const int Height = 80;

    /// <summary>In a row that the actor only sees.</summary>
    public static readonly PositionDto Block = new(10, 1);

    /// <inheritdoc cref="Block"/>
    public static readonly PositionDto Exit = new(20, 1);

    private readonly List<PositionDto> cells = [new(0, 0)];

    /// <summary>By cell, the step in which it was seen for the first time.</summary>
    private readonly Dictionary<PositionDto, int> firstSeen = [];

    /// <param name="steps">The length.</param>
    public LongWayEpisode(int steps)
    {
        See(0);
        var place = 0;
        for (var number = 1; number <= steps; number++)
        {
            var isBlocked = number % 10 == 8;
            place += isBlocked ? 0 : number % 10 == 9 ? -1 : 1;
            var (from, to) = (cells[^1], GetCell(place));
            cells.Add(to);
            var added = See(number);
            Steps.Add(new ViewedStepDto(
                number,
                Turn: ((number - 1) / 3) + 1,
                Actor: 1,
                from,
                isBlocked ? "down-left" : (to.X - from.X, to.Y - from.Y) switch
                {
                    (1, 0) => "right",
                    (-1, 0) => "left",
                    (0, 1) => "up",
                    _ => "down",
                },
                isBlocked ? "blocked" : "moved",
                isBlocked ? [] : [new ObjectShiftDto(1, from, to)],
                GetRuns(GetVisible(number)),
                GetRuns(added)));
        }
    }

    public List<ViewedStepDto> Steps { get; } = [];

    public PositionDto GetActor(int step) => cells[step];

    public HashSet<PositionDto> GetVisible(int step)
    {
        var (x, y) = (cells[step].X, cells[step].Y);
        return
        [
            .. new PositionDto[] { new(x, y), new(x - 1, y), new(x + 1, y), new(x, y - 1), new(x, y + 1) }
                .Where(cell => cell.X is >= 0 and < Width && cell.Y is >= 0 and < Height),
        ];
    }

    /// <summary>The cells that were seen at the start or after any step up to this one.</summary>
    public HashSet<PositionDto> GetExplored(int step) =>
        [.. firstSeen.Where(item => item.Value <= step).Select(item => item.Key)];

    public ViewedMapDto GetMap(int step) => new(
        Width,
        Height,
        [
            new MapObjectDto { Id = 3, Kind = "block", X = Block.X, Y = Block.Y },
            new MapObjectDto { Id = 2, Kind = "exit", X = Exit.X, Y = Exit.Y },
            new MapObjectDto { Id = 1, Kind = "actor", X = cells[step].X, Y = cells[step].Y },
        ],
        GetRuns(GetVisible(step)),
        GetRuns(GetExplored(step)),
        EnemyView: null,
        [new(1, ActorSides.Hero, Number: null, HasModel: false)]);

    /// <inheritdoc cref="TestEpisode.GetSteps"/>
    public PagedListDto<ViewedStepDto> GetSteps(int from, int take) => new([.. Steps.Skip(from - 1).Take(take)], Steps.Count);

    private HashSet<PositionDto> See(int step) => [.. GetVisible(step).Where(cell => firstSeen.TryAdd(cell, step))];

    /// <summary>A row of the way and the cell over its end, which leads to the next one.</summary>
    private static PositionDto GetCell(int place)
    {
        var (row, inRow) = Math.DivRem(place, Width + 1);
        var isToTheRight = row % 2 == 0;
        return inRow == Width
            ? new PositionDto(isToTheRight ? Width - 1 : 0, (2 * row) + 1)
            : new PositionDto(isToTheRight ? inRow : Width - 1 - inRow, 2 * row);
    }

    private static CellRunDto[] GetRuns(HashSet<PositionDto> cells) =>
    [
        .. from cell in cells
           where !cells.Contains(new PositionDto(cell.X - 1, cell.Y))
           orderby cell.Y, cell.X
           select new CellRunDto(
               cell.Y, cell.X, Enumerable.Range(cell.X, Width).First(to => !cells.Contains(new PositionDto(to + 1, cell.Y)))),
    ];
}
