using AiSandBox.Api.Dtos;

namespace AiSandBox.UI.Web.UnitTests.Features.Sandbox;

/// <summary>
/// An actor that walks round a block, against the clock, and always sees everything but what is behind it. What it sees from
/// each cell is drawn by hand. Every second round begins with a step against the block, after which it sees the same.
/// </summary>
internal sealed class RingEpisode
{
    public const int Width = 4;
    public const int Height = 3;

    /// <summary>By the place in the ring, from (0, 0) on. A: the actor, #: the block, ?: a cell that is not visible.</summary>
    private static readonly string[] Pictures =
    [
        "..??/.#../A...", ".?../.#../.A..", "?.../.#../..A.", "..../?#A./....",
        "..A./.#../?...", ".A../.#../.?..", "A.../.#../..??", "..../A#??/...?",
    ];

    private readonly List<int> places = [0];

    /// <param name="steps">The length.</param>
    public RingEpisode(int steps)
    {
        for (var number = 1; number <= steps; number++)
        {
            var place = places[^1];
            var isBlocked = number % 17 == 1;
            var next = isBlocked ? place : (place + 1) % Pictures.Length;
            places.Add(next);
            var (from, to) = (GetActor(place), GetActor(next));
            Steps.Add(new ViewedStepDto(
                number,
                Turn: ((number - 1) / 3) + 1,
                Actor: 1,
                from,
                isBlocked ? "up-right" : GetAction(from, to),
                isBlocked ? "blocked" : "moved",
                isBlocked ? [] : [new ObjectShiftDto(1, from, to)],
                GetRuns(DrawnVision.FromPicture(GetPicture(number), hidden: "?")),
                GetRuns([.. GetExplored(number).Except(GetExplored(number - 1))])));
        }
    }

    public List<ViewedStepDto> Steps { get; } = [];

    /// <summary>The rows of the drawing after a step, the top one first.</summary>
    public string[] GetPicture(int step) => Pictures[places[step]].Split('/');

    /// <summary>The cells that were visible after any step up to this one, as (Row, Column) of the drawing.</summary>
    public HashSet<(int Row, int Column)> GetExplored(int step) =>
    [
        .. places.Take(step + 1).Distinct().SelectMany(place => DrawnVision.FromPicture(Pictures[place].Split('/'), hidden: "?")),
    ];

    public ViewedMapDto GetMap(int step) => new(
        Width,
        Height,
        [
            new MapObjectDto { Id = 3, Kind = "block", X = 1, Y = 1 },
            new MapObjectDto { Id = 2, Kind = "exit", X = 3, Y = 2 },
            new MapObjectDto { Id = 1, Kind = "actor", X = GetActor(places[step]).X, Y = GetActor(places[step]).Y },
        ],
        GetRuns(DrawnVision.FromPicture(GetPicture(step), hidden: "?")),
        GetRuns(GetExplored(step)),
        EnemyView: null,
        [new(1, ActorSides.Hero, Number: null, HasModel: false)]);

    /// <inheritdoc cref="TestEpisode.GetSteps"/>
    public PagedListDto<ViewedStepDto> GetSteps(int from, int take, int? total = null)
    {
        var played = Steps.Take(total ?? Steps.Count).ToList();
        return new PagedListDto<ViewedStepDto>([.. played.Skip(from - 1).Take(take)], played.Count);
    }

    private static PositionDto GetActor(int place)
    {
        var index = Pictures[place].IndexOf('A', StringComparison.Ordinal);
        return new PositionDto(index % (Width + 1), Height - 1 - (index / (Width + 1)));
    }

    private static string GetAction(PositionDto from, PositionDto to) => (to.X - from.X, to.Y - from.Y) switch
    {
        (1, 0) => "right",
        (-1, 0) => "left",
        (0, 1) => "up",
        _ => "down",
    };

    private static CellRunDto[] GetRuns(HashSet<(int Row, int Column)> cells) =>
    [
        .. from y in Enumerable.Range(0, Height)
           let row = Height - 1 - y
           from x in Enumerable.Range(0, Width)
           where cells.Contains((row, x)) && !cells.Contains((row, x - 1))
           select new CellRunDto(y, x, Enumerable.Range(x, Width).First(to => !cells.Contains((row, to + 1)))),
    ];
}
