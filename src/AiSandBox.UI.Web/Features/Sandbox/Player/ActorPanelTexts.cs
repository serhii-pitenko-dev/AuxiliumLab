using AiSandBox.UI.Web.Shell;

namespace AiSandBox.UI.Web.Features.Sandbox.Player;

/// <summary>The panel of the chosen actor in words.</summary>
internal static class ActorPanelTexts
{
    /// <summary><c>Enemy 2 · next move: step 345</c>, without a next step only the actor.</summary>
    public static string GetTitle(EpisodePlayer player)
    {
        var name = player.ChosenActor is { } actor ? JournalTexts.GetActor(actor.Id, player.Map) : "All actors";
        return player.NextMove.Step is { } step ? $"{name} · next move: step {Format.Count(step.Number)}" : name;
    }

    /// <summary>Why there are no probabilities. Null when there are some.</summary>
    public static string? GetReason(NextMove move) => move.State switch
    {
        NextMoveState.NoActor => "Choose one actor to see the probabilities of its next move.",
        NextMoveState.NoModel => "No probabilities: this actor has no trained model.",
        NextMoveState.Reading => "Reading the next move...",
        NextMoveState.Failed => $"The next move could not be read. {ErrorTexts.Get(move.Failure!.Code)}",
        NextMoveState.NoMoreMoves => "This actor does not move any more in this episode.",
        NextMoveState.NotPlayedYet => "The next move is not played yet.",
        NextMoveState.NoData => "No data: the probabilities of this move were not recorded.",
        _ => null,
    };
}
