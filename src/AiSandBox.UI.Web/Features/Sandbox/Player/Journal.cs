using AiSandBox.Api.Dtos;
using AiSandBox.UI.Web.Api;

namespace AiSandBox.UI.Web.Features.Sandbox.Player;

/// <param name="Step">Its number.</param>
/// <param name="Text">In words.</param>
/// <param name="Move">The step, when its probabilities belong into the line: that of a chosen actor with a trained model.</param>
internal sealed record JournalLine(int Step, string Text, ViewedStepDto? Move = null);

/// <param name="Lines">The newest first.</param>
/// <param name="Total">See <see cref="ActorStepPage.Total"/>. Of all actors: the number of the shown step.</param>
/// <param name="IsIncomplete">A read was refused or given up, so lines can be missing.</param>
internal sealed record JournalPage(IReadOnlyList<JournalLine> Lines, int Total, bool IsIncomplete = false);

/// <summary>
/// The steps of the chosen actor, or of all, in words, the shown one first and only up to it. The lines near the shown step are
/// made from the steps of the player; for the others it reads and keeps <see cref="StepPieces"/> or <see cref="ActorSteps"/> of
/// its own.
/// </summary>
internal sealed class Journal : IDisposable
{
    /// <summary>For a list that nobody sees any more.</summary>
    private static readonly JournalPage Dropped = new([], 0, IsIncomplete: true);

    private readonly EpisodePlayer player;
    private readonly IEpisodeSource source;
    private readonly StepPieces pieces;
    private readonly CancellationTokenSource closing = new();

    /// <summary>Of the chosen actor. Null until they are needed.</summary>
    private ActorSteps? actorSteps;

    /// <summary>Cancelled when another actor is chosen: nobody waits for the lines of the one before.</summary>
    private CancellationTokenSource choice = new();

    public Journal(EpisodePlayer player, IEpisodeSource source)
    {
        this.player = player;
        this.source = source;
        var token = closing.Token;
        pieces = new StepPieces(first => source.ReadStepsAsync(first, StepPieces.PieceSize, token));
    }

    /// <summary>The number of steps that are kept for lines.</summary>
    public int KeptSteps => pieces.Count + (actorSteps?.Count ?? 0);

    /// <summary>How the episode ended, over the first line. Null while the shown step is not the last one.</summary>
    public string? End =>
        player.IsAtEnd ? JournalTexts.GetEnd(player.Progress.End!, player.Progress.Steps) : null;

    public void Dispose()
    {
        closing.Cancel();
        closing.Dispose();
        choice.Cancel();
        choice.Dispose();
        actorSteps?.Dispose();
    }

    /// <summary>Another actor was chosen. Every wait for lines ends, and the steps of the one before are forgotten.</summary>
    public void DropActor()
    {
        choice.Cancel();
        choice.Dispose();
        choice = new CancellationTokenSource();
        actorSteps?.Dispose();
        actorSteps = null;
    }

    /// <summary>The lines up to the step that is shown at the end of the read.</summary>
    /// <param name="start">The first line, 0 for the newest one.</param>
    /// <param name="count">Fewer lines when there are not so many.</param>
    /// <param name="cancellationToken">Ends the wait, but not the read: the next call needs it too.</param>
    public async Task<JournalPage> GetLinesAsync(int start, int count, CancellationToken cancellationToken)
    {
        if (choice.IsCancellationRequested)
        {
            return Dropped;
        }

        var chosen = choice.Token;
        using var waiting = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, chosen);
        while (true)
        {
            var shown = player.Shown;
            JournalPage page;
            ApiException? refusal;
            try
            {
                // Without enemies the steps of the hero are all steps.
                (page, refusal) = player is { Map.HasEnemies: true, ChosenActor: { } actor }
                    ? await GetLinesOfActorAsync(actor, shown, start, count, waiting.Token)
                    : await GetLinesOfAllAsync(shown, start, count, waiting.Token);
            }
            catch (Exception exception) when (exception is OperationCanceledException or ObjectDisposedException)
            {
                // The list knows only its own token.
                cancellationToken.ThrowIfCancellationRequested();
                return Dropped;
            }

            if (chosen.IsCancellationRequested)
            {
                return Dropped;
            }

            if (player.Shown != shown)
            {
                // Lines and errors of a step that was left meanwhile.
                continue;
            }

            if (refusal is not null)
            {
                player.Fail(refusal);
            }

            return page;
        }
    }

    private async Task<(JournalPage Page, ApiException? Refusal)> GetLinesOfAllAsync(
        int shown, int start, int count, CancellationToken cancellationToken)
    {
        var newest = shown - start;
        var oldest = Math.Max(1, newest - count + 1);
        var numbers = Enumerable.Range(oldest, Math.Max(0, newest - oldest + 1)).Reverse().ToArray();

        // Taken before the wait: the player can drop steps during it, and the list does not ask again by itself.
        var steps = numbers.Select(player.Find).ToArray();
        var missing = numbers.Where((_, line) => steps[line] is null).ToArray();
        ApiException? refusal = null;
        if (missing.Length > 0)
        {
            try
            {
                foreach (var step in await pieces.ReadAsync(missing[^1], missing[0]).WaitAsync(cancellationToken))
                {
                    steps[newest - step.Number] = step;
                }
            }
            catch (ApiException exception)
            {
                // Only what was refused has no text: a line of the same request can still have its step.
                for (var line = 0; line < steps.Length; line++)
                {
                    steps[line] ??= pieces.Find(numbers[line]) ?? player.Find(numbers[line]);
                }

                refusal = exception;
            }
        }

        var createLine = GetLineFactory();
        return (
            new JournalPage(
                [
                    .. numbers.Select((number, line) =>
                        steps[line] is { } step ? createLine(step) : new JournalLine(number, $"Step {number}: not available")),
                ],
                shown,
                refusal is not null),
            refusal);
    }

    /// <summary>The shown step can be one of another actor, which is no line then.</summary>
    private async Task<(JournalPage Page, ApiException? Refusal)> GetLinesOfActorAsync(
        ViewedActorDto actor, int shown, int start, int count, CancellationToken cancellationToken)
    {
        if (actorSteps is null)
        {
            var token = choice.Token;
            actorSteps = new ActorSteps(
                (before, take) => source.ReadActorStepsAsync(actor.Id, before, take, token), player.Find, actor.Id);
        }

        var steps = actorSteps;
        ActorStepPage page;
        ApiException? refusal = null;
        try
        {
            page = await steps.ReadAsync(shown, start, count, cancellationToken);
        }
        catch (ApiException exception)
        {
            page = steps.GetKnown(shown, start, count);
            refusal = exception;
        }

        return (new JournalPage([.. page.Steps.Select(GetLineFactory())], page.Total, refusal is not null), refusal);
    }

    private Func<ViewedStepDto, JournalLine> GetLineFactory()
    {
        var (map, exit) = (player.Map, player.Map?.Exit);
        var hasProbabilities = player.ChosenActor is { HasModel: true };
        return step => new JournalLine(
            step.Number, JournalTexts.GetLine(step, exit, map), hasProbabilities ? step : null);
    }
}
