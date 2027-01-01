using AiSandBox.Api.Dtos;
using AiSandBox.UI.Web.Features.EpisodeForms;
using AiSandBox.UI.Web.Features.Series;
using AiSandBox.UI.Web.Shell;

namespace AiSandBox.UI.Web.Features.Statistics.Charts.Runs;

/// <summary>A setting in which the series on a chart can differ.</summary>
/// <param name="Name">For the tooltip.</param>
/// <param name="Get">Its value in words. Null when it has no meaning in this series: then it does not differ from another one.</param>
/// <param name="Warning">What the page says when it differs. Null when it says nothing or something of its own.</param>
/// <param name="Axis">With this horizontal axis there is no warning.</param>
public sealed record RunSetting(string Name, Func<SeriesDto, string?> Get, string? Warning = null, RunAxis? Axis = null)
{
    /// <summary>A ready map has none.</summary>
    public static readonly RunSetting EnemySetting = new(
        "Setting of the enemies",
        series => EnemyAmounts.Get(series.Enemies) is { } amount ? EnemyAmounts.GetText(amount) : null);

    public static readonly RunSetting EnemyCount =
        new("Number of enemies", series => Format.Count(series.Enemies.Count ?? 0));

    public static readonly IReadOnlyList<RunSetting> All =
    [
        new("Map size", series => $"{series.Width}x{series.Height}", "The map sizes are different.", RunAxis.MapSize),
        new(
            "Share of blocks",
            series => series.BlockSharePercent is { } share ? $"{share}%" : null,
            "The shares of blocks are different.",
            RunAxis.BlockShare),
        new("Map source", series => SeriesTexts.GetMapSource(series.MapSource)),
        new("Seed", series => series.Seed.ToString(Format.Culture)),
        new("Episodes", series => Format.Count(series.Episodes), "The numbers of episodes are different."),
        new(
            // It is meant to grow with the map.
            "Maximum turns",
            series => Format.Count(series.MaxTurns),
            "The maximum turns are different.",
            RunAxis.MapSize),
        new("Speed of the hero", series => Format.Count(series.ActorSpeed), "The speeds of the hero are different."),
        new(
            "Vision radius of the hero",
            series => SeriesTexts.GetVision(series.VisionRadius),
            "The vision radii of the hero are different.",
            RunAxis.VisionRadius),
        // The warning about both is in RunDifferences.
        EnemySetting,
        EnemyCount,
        new(
            "Speed of the enemies",
            series => OfEnemies(series, enemies => Format.Count(enemies.Speed)),
            "The speeds of the enemies are different."),
        new(
            "Vision radius of the enemies",
            series => OfEnemies(series, enemies => SeriesTexts.GetVision(enemies.VisionRadius)),
            "The vision radii of the enemies are different."),
        new(
            "Smallest distance of the enemies",
            series => OfEnemies(series, enemies => enemies.Distance is { } cells ? Format.Count(cells) : null),
            "The smallest distances of the enemies are different."),
    ];

    public bool Differs(IEnumerable<SeriesDto> series) => series.Select(Get).OfType<string>().Distinct().Skip(1).Any();

    /// <summary>Without enemies their settings are only defaults.</summary>
    private static string? OfEnemies(SeriesDto series, Func<EnemiesDto, string?> get) =>
        series.Enemies.Count > 0 ? get(series.Enemies) : null;
}
