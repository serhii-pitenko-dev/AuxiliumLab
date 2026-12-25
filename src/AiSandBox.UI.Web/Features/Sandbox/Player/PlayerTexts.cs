using AiSandBox.UI.Web.Shell;

namespace AiSandBox.UI.Web.Features.Sandbox.Player;

internal static class PlayerTexts
{
    /// <summary>
    /// <c>Step 12 of 534 · Turn 4</c>, with enemies <c>Step 12 of 534 (all actors) · Turn 4 · Enemy 2</c>, and what the player
    /// waits for.
    /// </summary>
    public static string GetPosition(EpisodePlayer player)
    {
        if (player.HasNoMap)
        {
            return "There is no map: the live run ended before it was made.";
        }

        var position = $"Step {Format.Count(player.Shown)} of {Format.Count(player.Progress.Steps)}";
        var hasEnemies = player.Map is { HasEnemies: true };
        if (hasEnemies)
        {
            position += " (all actors)";
        }

        if (player.ShownStep is { } step)
        {
            position += $" · Turn {Format.Count(step.Turn)}";
            if (hasEnemies)
            {
                position += $" · {JournalTexts.GetActor(step.Actor, player.Map)}";
            }
        }

        return player switch
        {
            { Target: { } target } => $"{position} · reading step {Format.Count(target)}...",
            { IsPlaying: true, Progress.End: null } when player.Shown >= player.Progress.Steps =>
                $"{position} · waiting for Host...",
            _ => position,
        };
    }
}
