using AiSandBox.UI.Web.Api;

namespace AiSandBox.UI.Web.Features.Sandbox.Player;

/// <param name="Step">Its number.</param>
/// <param name="Text">In words.</param>
internal sealed record JournalLine(int Step, string Text);

/// <summary>
/// The steps in words, the shown one first and only up to it. The lines near the shown step are made from the steps of the
/// player; for the others it reads and keeps <see cref="StepPieces"/> of its own.
/// </summary>
internal sealed class Journal : IDisposable
{
    private readonly EpisodePlayer player;
    private readonly StepPieces pieces;
    private readonly CancellationTokenSource closing = new();

    public Journal(EpisodePlayer player, IEpisodeSource source)
    {
        this.player = player;
        var token = closing.Token;
        pieces = new StepPieces(first => source.ReadStepsAsync(first, StepPieces.PieceSize, token));
    }

    /// <summary>The number of lines. Line i is the step <see cref="EpisodePlayer.Shown"/> - i.</summary>
    public int Count => player.Shown;

    /// <summary>The number of steps that are kept for lines.</summary>
    public int KeptSteps => pieces.Count;

    /// <summary>How the episode ended, over the first line. Null while the shown step is not the last one.</summary>
    public string? End =>
        player.IsAtEnd ? JournalTexts.GetEnd(player.Progress.End!, player.Progress.Steps) : null;

    public void Dispose()
    {
        closing.Cancel();
        closing.Dispose();
    }

    /// <param name="start">The first line, 0 for the newest one.</param>
    /// <param name="count">Fewer lines when there are not so many.</param>
    /// <param name="cancellationToken">Ends the wait, but not the read: the next call needs it too.</param>
    public async Task<IReadOnlyList<JournalLine>> GetLinesAsync(
        int start, int count, CancellationToken cancellationToken)
    {
        var newest = player.Shown - start;
        var oldest = Math.Max(1, newest - count + 1);
        var numbers = Enumerable.Range(oldest, Math.Max(0, newest - oldest + 1)).Reverse().ToArray();

        // Taken before the wait: the player can drop steps during it, and the list does not ask again by itself.
        var steps = numbers.Select(player.Find).ToArray();
        var missing = numbers.Where((_, line) => steps[line] is null).ToArray();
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

                player.Fail(exception);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                // The player is closed; nobody sees the lines.
            }
        }

        var exit = player.Map?.Exit;
        return
        [
            .. numbers.Select((number, line) => new JournalLine(
                number,
                steps[line] is { } step ? JournalTexts.GetLine(step, exit) : $"Step {number}: not available")),
        ];
    }
}
