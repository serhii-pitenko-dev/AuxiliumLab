using AiSandBox.Api.Dtos;
using AiSandBox.UI.Web.Api;

namespace AiSandBox.UI.Web.Features.Sandbox.Player;

internal static class MapTexts
{
    /// <summary><c>(8,5) exit, actor 1</c> or <c>(8,5) empty, not visible</c></summary>
    public static string GetCell(PositionDto cell, EpisodeMap map)
    {
        var objects = map.GetObjectsIn(cell)
            .Select(item => item.Kind == MapObjectKinds.Actor ? $"actor {item.Id}" : item.Kind)
            .ToArray();
        return $"{JournalTexts.GetCell(cell)} {(objects.Length == 0 ? "empty" : string.Join(", ", objects))}"
            + (map.IsVisible(cell) ? "" : ", not visible");
    }
}
