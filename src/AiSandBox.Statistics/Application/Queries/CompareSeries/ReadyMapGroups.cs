using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Statistics.Application.Queries.CompareSeries;

/// <summary>Which series are played on an equal ready map. Compared once for the whole answer.</summary>
internal static class ReadyMapGroups
{
    /// <summary>
    /// Every series with a ready map is in exactly one group, in the order of the series. A map that cannot be read is not equal
    /// to anything, so its series is alone.
    /// </summary>
    /// <returns>The ids of the series.</returns>
    public static IReadOnlyList<IReadOnlyList<long>> Create(IReadOnlyList<SeriesResults> series)
    {
        var groups = new List<(WorldState? Map, HashSet<GridObjectState> Objects, List<long> Ids)>();
        foreach (var results in series.Where(results => results.Progress.ReadyMap is not null))
        {
            var map = results.ReadyMap;
            var group = groups.Find(group => AreEqual(group.Map, group.Objects, map));
            if (group.Ids is null)
            {
                group = (map, map is null ? [] : [.. map.Objects], []);
                groups.Add(group);
            }

            group.Ids.Add(results.Progress.Id);
        }

        return [.. groups.Select(group => group.Ids)];
    }

    private static bool AreEqual(WorldState? one, HashSet<GridObjectState> objectsOfOne, WorldState? other) =>
        one is not null
        && other is not null
        && (one.Width, one.Height, one.Objects.Count) == (other.Width, other.Height, other.Objects.Count)
        && objectsOfOne.SetEquals(other.Objects);
}
