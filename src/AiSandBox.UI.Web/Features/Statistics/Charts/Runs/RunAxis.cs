using AiSandBox.Api.Dtos;
using AiSandBox.UI.Web.Features.Series;
using AiSandBox.UI.Web.Features.Statistics.Charts.Drawing;
using AiSandBox.UI.Web.Shell;

namespace AiSandBox.UI.Web.Features.Statistics.Charts.Runs;

/// <summary>A value on the horizontal axis. Series with the same one are a group.</summary>
/// <param name="Order">The groups are in this order, from the lowest.</param>
/// <param name="ThenBy">The same for groups with an equal <paramref name="Order"/>.</param>
/// <param name="Text">Under the group.</param>
public readonly record struct RunGroup(long Order, long ThenBy, string Text);

/// <summary>What the horizontal axis can show: a setting of the series.</summary>
public sealed class RunAxis : IAxisChoice
{
    /// <summary>With a ready map that of the map. 10x50 and 50x10 have the same number of cells and are two groups.</summary>
    public static readonly RunAxis MapSize = new(
        "Map size",
        series => new RunGroup((long)series.Width * series.Height, series.Width, $"{series.Width}x{series.Height}"));

    /// <summary>A ready map has none.</summary>
    public static readonly RunAxis BlockShare = new(
        "Share of blocks",
        series => series.BlockSharePercent is { } share ? new RunGroup(share, 0, $"{share}%") : null);

    /// <summary>The whole map last.</summary>
    public static readonly RunAxis VisionRadius = new(
        "Vision radius of the hero",
        series => new RunGroup(
            series.VisionRadius < 0 ? long.MaxValue : series.VisionRadius, 0, SeriesTexts.GetVision(series.VisionRadius)));

    /// <summary>As set, with a ready map that of the map.</summary>
    public static readonly RunAxis EnemyCount = new(
        "Number of enemies",
        series => new RunGroup(series.Enemies.Count ?? 0, 0, Format.Count(series.Enemies.Count ?? 0)));

    /// <summary>The default first.</summary>
    public static readonly IReadOnlyList<RunAxis> All = [MapSize, BlockShare, VisionRadius, EnemyCount];

    private RunAxis(string name, Func<SeriesDto, RunGroup?> getGroup) => (Name, GetGroup) = (name, getGroup);

    public string Name { get; }

    /// <summary>Null when the series has no such value. Then it is not drawn.</summary>
    public Func<SeriesDto, RunGroup?> GetGroup { get; }
}
