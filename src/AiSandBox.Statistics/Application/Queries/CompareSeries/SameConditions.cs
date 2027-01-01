using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Statistics.Application.Queries.CompareSeries;

/// <summary>
/// Whether the results of several series can be compared fairly: only the brains of one side differ. The order of the series
/// does not matter.
/// </summary>
internal static class SameConditions
{
    /// <summary>
    /// One series always has the same conditions, also when its ready map cannot be read.
    /// </summary>
    /// <param name="series">With different ids.</param>
    /// <param name="readyMaps">The <see cref="ReadyMapGroups"/> of these series.</param>
    public static bool AreMet(IReadOnlyList<SeriesResults> series, IReadOnlyList<IReadOnlyList<long>> readyMaps) =>
        series.Skip(1).All(other => HaveSameSettings(series[0], other) && HaveSameMaps(series[0], other, readyMaps))
        && (AreAllEqual(series, settings => (settings.ActorBrain, settings.ModelId))
            || AreAllEqual(series, settings => (settings.Enemies.Brain, settings.Enemies.ModelId)));

    /// <summary>Over all series together: with pairs, two different sides could be equal in two pairs.</summary>
    private static bool AreAllEqual<T>(IReadOnlyList<SeriesResults> series, Func<SeriesSettings, T> getBrain) =>
        series.Select(results => getBrain(results.Progress.Settings)).Distinct().Count() <= 1;

    /// <summary>
    /// Without the brains of both sides. The whole records, so that a setting that is added later is compared too. The model is
    /// a part of the brain. Also without the way in which the number of the enemies was set: the number itself is a setting of the
    /// map.
    /// </summary>
    private static bool HaveSameSettings(SeriesResults one, SeriesResults other)
    {
        var (settings, others) = (one.Progress.Settings, other.Progress.Settings);
        return settings with
        {
            ActorBrain = others.ActorBrain,
            ModelId = others.ModelId,
            EnemyAmount = others.EnemyAmount,
            Enemies = settings.Enemies with
            {
                Brain = others.Enemies.Brain,
                ModelId = others.Enemies.ModelId,
            },
        } == others;
    }

    private static bool HaveSameMaps(
        SeriesResults one, SeriesResults other, IReadOnlyList<IReadOnlyList<long>> readyMaps) =>
        (one.Progress.ReadyMap, other.Progress.ReadyMap) switch
        {
            // Generated from the settings, which are compared above, and the seed.
            (null, null) => one.Progress.Seed == other.Progress.Seed,
            (not null, not null) => readyMaps.Any(
                group => group.Contains(one.Progress.Id) && group.Contains(other.Progress.Id)),
            _ => false,
        };
}
