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
    public static bool AreMet(IReadOnlyList<SeriesResults> series) =>
        series.Skip(1).All(other => HaveSameSettings(series[0], other) && HaveSameMaps(series[0], other))
        && (AreAllEqual(
                series,
                progress => (progress.Settings.ActorBrain, progress.Settings.ModelId, GetNameOfDeleted(progress.Model)))
            || AreAllEqual(
                series,
                progress => (
                    progress.Settings.Enemies.Brain,
                    progress.Settings.Enemies.ModelId,
                    GetNameOfDeleted(progress.EnemyModel))));

    /// <summary>Over all series together: with pairs, two different sides could be equal in two pairs.</summary>
    private static bool AreAllEqual<T>(IReadOnlyList<SeriesResults> series, Func<SeriesProgress, T> getBrain) =>
        series.Select(results => getBrain(results.Progress)).Distinct().Count() <= 1;

    /// <summary>A deleted model has no id any more, so two of them differ only in their last names.</summary>
    private static string? GetNameOfDeleted(UsedModel? used) =>
        used is { IsDeleted: true } model ? model.Name : null;

    /// <summary>
    /// Without the brains of both sides. The whole records, so that a setting that is added later is compared too. The model is
    /// a part of the brain.
    /// </summary>
    private static bool HaveSameSettings(SeriesResults one, SeriesResults other)
    {
        var (settings, others) = (one.Progress.Settings, other.Progress.Settings);
        return settings with
        {
            ActorBrain = others.ActorBrain,
            ModelId = others.ModelId,
            Enemies = settings.Enemies with
            {
                Brain = others.Enemies.Brain,
                ModelId = others.Enemies.ModelId,
            },
        } == others;
    }

    private static bool HaveSameMaps(SeriesResults one, SeriesResults other) =>
        (one.Progress.ReadyMap, other.Progress.ReadyMap) switch
        {
            // Generated from the settings, which are compared above, and the seed.
            (null, null) => one.Progress.Seed == other.Progress.Seed,
            (not null, not null) => AreEqual(one.ReadyMap, other.ReadyMap),
            _ => false,
        };

    /// <summary>A map that is missing, because it cannot be read, is not equal to anything.</summary>
    private static bool AreEqual(WorldState? one, WorldState? other) =>
        one is not null
        && other is not null
        && (one.Width, one.Height, one.Objects.Count) == (other.Width, other.Height, other.Objects.Count)
        && one.Objects.ToHashSet().SetEquals(other.Objects);
}
