using System.Globalization;
using System.Text.RegularExpressions;
using AiSandBox.SharedKernel;
using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Tests.Shared;

/// <summary>The expected steps of a case for one side.</summary>
/// <param name="Blocked">How many of the steps are blocked.</param>
internal sealed record BrainSteps(IReadOnlyList<ActorAction> Actions, int Blocked);

/// <summary>A map with the steps of the GoRight brain on it. (0, 0) is at the bottom left.</summary>
/// <param name="Name">The title in the file.</param>
/// <param name="Rows">The signs of the file, the top row first.</param>
internal sealed record BrainCase(
    string Name, int Radius, int ShortestPath, IReadOnlyList<string> Rows, BrainSteps Up, BrainSteps Down)
{
    /// <summary>Gives the actor with the id 1 the side <i>up</i>.</summary>
    public const long SeedOfUp = 2;

    /// <summary>Gives the actor with the id 1 the side <i>down</i>.</summary>
    public const long SeedOfDown = 1;

    /// <summary>The ready map. The actor has the id 1, the exit 2, the blocks the ids from 3.</summary>
    public WorldState State => new(Rows[0].Length, Rows.Count,
    [
        new(GridObjectKind.Actor, 1, Find('A').Single()),
        new(GridObjectKind.Exit, 2, Find('E').Single()),
        .. Find('#').Select((cell, index) => new GridObjectState(GridObjectKind.Block, 3 + index, cell)),
    ]);

    public override string ToString() => Name;

    private IEnumerable<Position> Find(char sign) =>
        from y in Enumerable.Range(0, Rows.Count)
        from x in Enumerable.Range(0, Rows[0].Length)
        where Rows[Rows.Count - 1 - y][x] == sign
        select new Position(x, y);
}

/// <summary>
/// The cases of <c>specs/0012-go-right-brain/brain-cases.md</c>. A test project links the file of the spec itself to
/// <c>Fixtures/brain-cases.md</c>, so there is no copy that could differ.
/// </summary>
internal static partial class BrainCases
{
    public static IReadOnlyList<BrainCase> All { get; } = Read();

    private static BrainCase[] Read()
    {
        var text = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "brain-cases.md"))
            .ReplaceLineEndings("\n");
        var cases = CasePattern().Matches(text).Select(ReadCase).ToArray();

        // A case that the pattern misses must not disappear silently.
        var titles = TitlePattern().Count(text);
        return cases.Length == titles
            ? cases
            : throw new InvalidDataException($"{cases.Length} of {titles} cases were read.");
    }

    private static BrainCase ReadCase(Match match)
    {
        var name = match.Groups["name"].Value;
        string[] rows =
        [
            .. match.Groups["rows"].Value.TrimEnd('\n').Split('\n')
                .Select(row => row.Replace(" ", "", StringComparison.Ordinal)),
        ];
        if (rows.Any(row => row.Length != rows[0].Length || row.Trim('A', 'E', '#', '.').Length > 0))
        {
            throw new InvalidDataException($"{name}: the map is damaged.");
        }

        var lists = new Dictionary<string, BrainSteps>();
        foreach (var line in match.Groups["lists"].Value.TrimEnd('\n').Split('\n'))
        {
            var list = ListPattern().Match(line);
            var steps = new BrainSteps(
                [.. list.Groups["steps"].Value.Split(", ").SelectMany(ReadSteps)],
                list.Groups["blocked"].Success ? ReadNumber(list, "blocked") : 0);
            if (steps.Actions.Count != ReadNumber(list, "count"))
            {
                throw new InvalidDataException($"{name}: the number of steps is not that of the list '{line}'.");
            }

            foreach (var side in list.Groups["sides"].Value.Split(" and "))
            {
                lists.Add(side, steps);
            }
        }

        return new BrainCase(name, ReadNumber(match, "radius"), ReadNumber(match, "path"), rows, lists["up"], lists["down"]);
    }

    /// <summary>For example <c>up-right</c> or <c>right x3</c>.</summary>
    private static IEnumerable<ActorAction> ReadSteps(string text)
    {
        var parts = text.Split(" x");
        var action = Enum.Parse<ActorAction>(parts[0].Replace("-", "", StringComparison.Ordinal), ignoreCase: true);
        return Enumerable.Repeat(action, parts.Length == 1 ? 1 : int.Parse(parts[1], CultureInfo.InvariantCulture));
    }

    private static int ReadNumber(Match match, string group) =>
        int.Parse(match.Groups[group].Value, CultureInfo.InvariantCulture);

    [GeneratedRegex(
        @"^### (?<name>B-\d+ [^\n]*)\n+```text\nradius (?<radius>-?\d+), shortest path (?<path>\d+)\n(?<rows>[^`]+)```\n+(?<lists>(- [^\n]+(\n|\z))+)",
        RegexOptions.Multiline | RegexOptions.ExplicitCapture)]
    private static partial Regex CasePattern();

    [GeneratedRegex(
        @"^- (?<sides>up and down|up|down): (?<count>\d+) steps?(, (?<blocked>\d+) blocked)?: (?<steps>.+)$",
        RegexOptions.ExplicitCapture)]
    private static partial Regex ListPattern();

    [GeneratedRegex("^### ", RegexOptions.Multiline)]
    private static partial Regex TitlePattern();
}
