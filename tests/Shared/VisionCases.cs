using System.Globalization;
using System.Text.RegularExpressions;
using AiSandBox.SharedKernel;

namespace AiSandBox.Tests.Shared;

/// <summary>A map with the cells that its actor sees. (0, 0) is at the bottom left.</summary>
/// <param name="Name">The title in the file and the variant.</param>
/// <param name="Rows">The signs of the file, the top row first.</param>
internal sealed record VisionCase(string Name, int Radius, IReadOnlyList<string> Rows)
{
    public int Width => Rows[0].Length;

    public int Height => Rows.Count;

    public Position Actor => Find("A").Single();

    public IReadOnlyList<Position> Blocks => Find("#x");

    public IReadOnlyList<Position> Targets => Find("Ee");

    /// <summary>By Y and then by X.</summary>
    public IReadOnlyList<Position> Visible => Find("A.#E");

    /// <summary>The visible cells of each row from left to right as (Y, From, To), taken from the signs, not from the cells.</summary>
    public IReadOnlyList<(int Y, int From, int To)> Runs =>
    [
        .. from y in Enumerable.Range(0, Height)
           from Match run in Regex.Matches(Rows[Height - 1 - y], "[A.#E]+")
           select (y, run.Index, run.Index + run.Length - 1),
    ];

    /// <summary>An episode can start from it: it is not too narrow and has one target, which the actor can reach.</summary>
    public bool IsReadyMap
    {
        get
        {
            var reached = new HashSet<Position> { Actor };
            var waiting = new Queue<Position>(reached);
            while (waiting.TryDequeue(out var cell))
            {
                foreach (var next in from x in Enumerable.Range(cell.X - 1, 3)
                                     from y in Enumerable.Range(cell.Y - 1, 3)
                                     where x >= 0 && x < Width && y >= 0 && y < Height && !"#x".Contains(Rows[Height - 1 - y][x])
                                     select new Position(x, y))
                {
                    if (reached.Add(next))
                    {
                        waiting.Enqueue(next);
                    }
                }
            }

            return Width >= 2 && Targets.Count == 1 && reached.Contains(Targets[0]);
        }
    }

    public override string ToString() => Name;

    /// <summary>The cells with one of the signs, by Y and then by X.</summary>
    private Position[] Find(string signs) =>
    [
        .. from y in Enumerable.Range(0, Height)
           from x in Enumerable.Range(0, Width)
           where signs.Contains(Rows[Height - 1 - y][x], StringComparison.Ordinal)
           select new Position(x, y),
    ];
}

/// <summary>
/// The cases of <c>specs/0009-actor-vision/vision-cases.md</c>. A test project links the file of the spec itself to
/// <c>Fixtures/vision-cases.md</c>, so there is no copy that could differ.
/// </summary>
internal static partial class VisionCases
{
    // Before the properties: they are filled in this order.
    private static readonly char[] Signs = [.. "A.?#xEe"];

    /// <summary>As they are in the file.</summary>
    public static IReadOnlyList<VisionCase> Drawn { get; } = Read();

    /// <summary>Every case turned by 0, 90, 180 and 270 degrees, each also mirrored.</summary>
    public static IReadOnlyList<VisionCase> All { get; } = [.. Drawn.SelectMany(GetVariants)];

    private static VisionCase[] Read()
    {
        var text = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "vision-cases.md"))
            .ReplaceLineEndings("\n");
        var cases = CasePattern().Matches(text).Select(match => new VisionCase(
            match.Groups["name"].Value,
            int.Parse(match.Groups["radius"].Value, CultureInfo.InvariantCulture),
            [
                .. match.Groups["rows"].Value.TrimEnd('\n').Split('\n')
                    .Select(row => row.Replace(" ", "", StringComparison.Ordinal)),
            ]))
            .ToArray();

        // A case that the pattern misses must not disappear silently.
        var titles = TitlePattern().Count(text);
        if (cases.Length != titles
            || cases.Any(item => item.Rows.Any(row => row.Length != item.Width || row.Trim(Signs).Length > 0)))
        {
            throw new InvalidDataException($"{cases.Length} of {titles} cases were read, or a map is damaged.");
        }

        return cases;
    }

    private static IEnumerable<VisionCase> GetVariants(VisionCase drawn)
    {
        var rows = drawn.Rows;
        for (var angle = 0; angle < 360; angle += 90)
        {
            yield return drawn with { Name = $"{drawn.Name}, {angle} degrees", Rows = rows };
            yield return drawn with
            {
                Name = $"{drawn.Name}, {angle} degrees, mirrored",
                Rows = [.. rows.Select(row => string.Concat(row.Reverse()))],
            };
            rows = Turn(rows);
        }
    }

    /// <summary>Clockwise.</summary>
    private static string[] Turn(IReadOnlyList<string> rows) =>
    [
        .. Enumerable.Range(0, rows[0].Length)
            .Select(column => string.Concat(rows.Reverse().Select(row => row[column]))),
    ];

    [GeneratedRegex(@"^### (?<name>V-\d+ [^\n]*)\n+```text\nradius (?<radius>\d+)\n(?<rows>[^`]+)```", RegexOptions.Multiline)]
    private static partial Regex CasePattern();

    [GeneratedRegex("^### ", RegexOptions.Multiline)]
    private static partial Regex TitlePattern();
}
