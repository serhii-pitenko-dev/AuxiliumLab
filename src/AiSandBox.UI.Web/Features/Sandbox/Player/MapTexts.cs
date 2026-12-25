using AiSandBox.Api.Dtos;
using AiSandBox.UI.Web.Api;

namespace AiSandBox.UI.Web.Features.Sandbox.Player;

internal static class MapTexts
{
    /// <summary>
    /// <c>(8,5) exit, actor 1</c> or <c>(8,5) empty, not visible</c>, with enemies
    /// <c>(8,5) enemy 2, not visible to the hero, seen by an enemy</c>
    /// </summary>
    public static string GetCell(PositionDto cell, EpisodeMap map)
    {
        var objects = map.GetObjectsIn(cell)
            .Select(item => item.Kind is MapObjectKinds.Actor or MapObjectKinds.Enemy
                ? JournalTexts.GetActor(item.Id, map).ToLowerInvariant()
                : item.Kind)
            .ToArray();
        return $"{JournalTexts.GetCell(cell)} {(objects.Length == 0 ? "empty" : string.Join(", ", objects))}"
            + (map.IsVisible(cell) ? "" : map.HasEnemies ? ", not visible to the hero" : ", not visible")
            + (map.IsSeenByAnEnemy(cell) ? ", seen by an enemy" : "");
    }
}
