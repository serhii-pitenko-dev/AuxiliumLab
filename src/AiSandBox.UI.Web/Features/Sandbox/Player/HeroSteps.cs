using AiSandBox.Api.Dtos;
using AiSandBox.UI.Web.Api;

namespace AiSandBox.UI.Web.Features.Sandbox.Player;

/// <param name="Steps">The newest first.</param>
/// <param name="Total">
/// One more than the known ones as long as there are earlier ones: how many is not known before they are read.
/// </param>
internal sealed record HeroStepPage(IReadOnlyList<ViewedStepDto> Steps, int Total);

/// <summary>
/// The steps of the hero for the journal, back from the shown step. Between two of them can be hundreds of steps of the
/// enemies, so they are asked for by their numbers and not by their place. They are in pieces of at most 100 steps. The places
/// of all pieces are kept, the steps only of the 10 pieces nearest to what was asked for last.
/// </summary>
/// <param name="readBefore">Reads the last steps of the hero before a number: number, count.</param>
/// <param name="find">A step of any actor that the player has.</param>
/// <param name="isHero">Whether this actor is the hero.</param>
internal sealed class HeroSteps(
    Func<int, int, Task<PagedListDto<ViewedStepDto>>> readBefore,
    Func<int, ViewedStepDto?> find,
    Func<int, bool> isHero) : IDisposable
{
    public const int PieceSize = 100;
    public const int MaxPieces = 10;

    /// <summary>The newest first. Between them is no other step of the hero.</summary>
    private readonly List<Piece> pieces = [];

    /// <summary>One call after another: each needs the pieces of the one before.</summary>
    private readonly SemaphoreSlim turn = new(1);

    /// <summary>After the newest piece there is no step of the hero up to this number.</summary>
    private int covered;

    /// <summary>There is no step of the hero before the oldest piece. At the beginning of the episode there is none at all.</summary>
    private bool isComplete = true;

    /// <summary>The number of steps that are kept.</summary>
    public int Count => pieces.Sum(piece => piece.Steps?.Count ?? 0);

    public void Dispose() => turn.Dispose();

    /// <summary>The steps up to the shown one. A read goes on when the wait for it is given up: the next call needs it too.</summary>
    /// <exception cref="ApiException">A read was refused. See <see cref="GetKnown"/>.</exception>
    public Task<HeroStepPage> ReadAsync(int shown, int start, int count, CancellationToken cancellationToken) =>
        ReadInTurnAsync(shown, start, count, cancellationToken).WaitAsync(cancellationToken);

    /// <summary>The same without a read: it ends before the first step that is not here.</summary>
    public HeroStepPage GetKnown(int shown, int start, int count)
    {
        var newestFirst = pieces.TakeWhile(piece => piece.Steps is not null)
            .SelectMany(piece => piece.Steps!.AsEnumerable().Reverse())
            .Where(step => step.Number <= shown)
            .ToList();
        return new HeroStepPage([.. newestFirst.Skip(start).Take(count)], newestFirst.Count);
    }

    private async Task<HeroStepPage> ReadInTurnAsync(int shown, int start, int count, CancellationToken cancellationToken)
    {
        await turn.WaitAsync(cancellationToken);
        try
        {
            Cover(shown);
            if (pieces.Count == 0 && !isComplete)
            {
                await ReadEarlierAsync();
            }

            var newer = await CountAfterAsync(shown);
            while (!isComplete && pieces.Sum(piece => piece.Count) - newer < start + count)
            {
                cancellationToken.ThrowIfCancellationRequested();
                await ReadEarlierAsync();
            }

            var known = pieces.Sum(piece => piece.Count) - newer;
            return new HeroStepPage(await TakeAsync(newer + start, count), isComplete ? known : known + 1);
        }
        finally
        {
            turn.Release();
        }
    }

    /// <summary>Goes on with the steps that the player has, or begins anew at another place of the episode.</summary>
    private void Cover(int shown)
    {
        while (covered < shown && find(covered + 1) is { } step)
        {
            covered++;
            if (isHero(step.Actor))
            {
                Append(step);
            }
        }

        if (covered < shown || (!isComplete && shown < (pieces.Count == 0 ? covered : pieces[^1].First)))
        {
            pieces.Clear();
            covered = shown;
            isComplete = shown == 0;
        }
    }

    private void Append(ViewedStepDto step)
    {
        if (pieces is [{ Steps: { } steps, Count: < PieceSize } newest, ..])
        {
            steps.Add(step);
            newest.Last = step.Number;
            newest.Count++;
            return;
        }

        pieces.Insert(0, new Piece([step]));
        DropFarFrom(0);
    }

    private async Task ReadEarlierAsync()
    {
        var answer = await readBefore(pieces.Count == 0 ? covered + 1 : pieces[^1].First, PieceSize);
        if (answer.Items.Count > 0)
        {
            pieces.Add(new Piece([.. answer.Items]));
            DropFarFrom(pieces.Count - 1);
        }

        isComplete = answer.Items.Count < PieceSize;
    }

    /// <summary>The known steps after this number.</summary>
    private async Task<int> CountAfterAsync(int number)
    {
        var count = 0;
        for (var index = 0; index < pieces.Count && pieces[index].Last > number; index++)
        {
            count += pieces[index].First > number
                ? pieces[index].Count
                : (await GetStepsAsync(index)).Count(step => step.Number > number);
        }

        return count;
    }

    /// <param name="skip">From the newest known step.</param>
    /// <param name="count">Fewer when there are not so many.</param>
    private async Task<IReadOnlyList<ViewedStepDto>> TakeAsync(int skip, int count)
    {
        List<ViewedStepDto> taken = [];
        for (var index = 0; index < pieces.Count && taken.Count < count; index++)
        {
            if (skip >= pieces[index].Count)
            {
                skip -= pieces[index].Count;
                continue;
            }

            var steps = await GetStepsAsync(index);
            taken.AddRange(steps.AsEnumerable().Reverse().Skip(skip).Take(count - taken.Count));
            skip = 0;
        }

        return taken;
    }

    private async Task<List<ViewedStepDto>> GetStepsAsync(int index)
    {
        var piece = pieces[index];
        if (piece.Steps is { } kept)
        {
            return kept;
        }

        var answer = await readBefore(piece.Last + 1, piece.Count);
        List<ViewedStepDto> steps = [.. answer.Items];
        piece.Steps = steps;
        DropFarFrom(index);
        return steps;
    }

    private void DropFarFrom(int center)
    {
        while (pieces.Count(piece => piece.Steps is not null) > MaxPieces)
        {
            var farthest = Enumerable.Range(0, pieces.Count).Where(index => pieces[index].Steps is not null)
                .MaxBy(index => Math.Abs(index - center));
            pieces[farthest].Steps = null;
        }
    }

    /// <param name="steps">At least one, in the order of their numbers.</param>
    private sealed class Piece(List<ViewedStepDto> steps)
    {
        public int First { get; } = steps[0].Number;

        public int Last { get; set; } = steps[^1].Number;

        public int Count { get; set; } = steps.Count;

        /// <summary>Null when they were dropped. They can be read again.</summary>
        public List<ViewedStepDto>? Steps { get; set; } = steps;
    }
}
