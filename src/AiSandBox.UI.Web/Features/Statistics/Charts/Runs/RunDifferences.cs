using AiSandBox.Api.Dtos;

namespace AiSandBox.UI.Web.Features.Statistics.Charts.Runs;

/// <summary>What the page says about the conditions of the drawn series, besides what is on the axis and the brains.</summary>
/// <param name="Warnings">Because of them the bars cannot be compared fairly.</param>
/// <param name="Remarks">Neutral.</param>
public sealed record RunDifferences(IReadOnlyList<string> Warnings, IReadOnlyList<string> Remarks)
{
    /// <param name="drawn">Only those that are drawn.</param>
    /// <param name="axis">The horizontal one.</param>
    /// <param name="readyMapGroups">See <see cref="SeriesComparisonDto"/>.</param>
    public static RunDifferences Find(
        IReadOnlyList<SeriesDto> drawn, RunAxis axis, IReadOnlyList<IReadOnlyList<long>> readyMapGroups)
    {
        List<string> warnings =
        [
            .. RunSetting.All
                .Where(setting => setting.Warning is not null && setting.Axis != axis && setting.Differs(drawn))
                .Select(setting => setting.Warning!),
        ];
        if (GetEnemyWarning(drawn, axis) is { } enemies)
        {
            warnings.Add(enemies);
        }

        if (GetMapWarning(drawn, axis, readyMapGroups) is { } maps)
        {
            warnings.Add(maps);
        }

        var haveDifferentSeeds = drawn.Where(IsGenerated).Select(series => series.Seed).Distinct().Skip(1).Any();
        return new RunDifferences(warnings, haveDifferentSeeds ? ["The seeds of the generated maps are different."] : []);
    }

    private static bool IsGenerated(SeriesDto series) => series.MapSource.Kind == MapSourceDto.Generated;

    /// <summary>
    /// An equal way and value is no difference, whatever number it gives on maps of different size. A ready map has only its number.
    /// </summary>
    private static string? GetEnemyWarning(IReadOnlyList<SeriesDto> drawn, RunAxis axis)
    {
        if (axis == RunAxis.EnemySetting || axis == RunAxis.EnemyCount)
        {
            return null;
        }

        return RunSetting.EnemySetting.Differs(drawn) ? "The settings of the enemies are different."
            : !drawn.All(IsGenerated) && RunSetting.EnemyCount.Differs(drawn) ? "The numbers of enemies are different."
            : null;
    }

    /// <summary>One sentence. With the axis <see cref="RunAxis.MapSize"/> only series of one size have to have the same map.</summary>
    private static string? GetMapWarning(
        IReadOnlyList<SeriesDto> drawn, RunAxis axis, IReadOnlyList<IReadOnlyList<long>> readyMapGroups)
    {
        var isWithinGroups = axis == RunAxis.MapSize;
        var groups = isWithinGroups
            ? drawn.GroupBy(series => axis.GetGroup(series)).Select(group => group.ToList()).ToList()
            : [[.. drawn]];
        var areMixed = groups.Exists(group => group.Exists(IsGenerated) && !group.TrueForAll(IsGenerated));
        var areDifferent = groups.Exists(group => group
            .Where(series => !IsGenerated(series))
            .Select(series => GetReadyMap(series.Id))
            .Distinct()
            .Skip(1)
            .Any());
        var where = isWithinGroups ? " within a map size" : "";
        return (areMixed, areDifferent) switch
        {
            (true, true) => $"Generated and ready maps are together{where}, and there are different ready maps.",
            (true, false) => $"Generated and ready maps are together{where}.",
            (false, true) => $"The ready maps are different{where}.",
            _ => null,
        };

        // The first series of its group. A map that is in no group is not known to be equal to another one.
        long GetReadyMap(long id) => readyMapGroups.FirstOrDefault(group => group.Contains(id)) is [var first, ..] ? first : id;
    }
}
