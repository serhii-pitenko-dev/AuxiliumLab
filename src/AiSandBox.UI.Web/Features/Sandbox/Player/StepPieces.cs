using AiSandBox.Api.Dtos;

namespace AiSandBox.UI.Web.Features.Sandbox.Player;

/// <summary>
/// The steps that the browser keeps for the journal: pieces of 100, at most 10 of them. The pieces farthest from what was
/// asked for last go first.
/// </summary>
/// <param name="read">Reads up to 100 steps from the given number.</param>
internal sealed class StepPieces(Func<int, Task<PagedListDto<ViewedStepDto>>> read)
{
    public const int PieceSize = 100;
    public const int MaxPieces = 10;

    private readonly Dictionary<int, IReadOnlyList<ViewedStepDto>> pieces = [];

    /// <summary>Reads that are running. A piece is never read twice at the same time.</summary>
    private readonly Dictionary<int, Task> reads = [];

    private int center;

    public int Count => pieces.Values.Sum(piece => piece.Count);

    public ViewedStepDto? Find(int number) =>
        pieces.TryGetValue(GetPiece(number), out var piece) && (number - 1) % PieceSize < piece.Count
            ? piece[(number - 1) % PieceSize]
            : null;

    /// <summary>
    /// Reads what is missing of these steps. A piece of a live run can have been read before Host had played all of it; then
    /// it is read again.
    /// </summary>
    public Task ReadAsync(int first, int last)
    {
        center = GetPiece((first + last) / 2);
        List<Task> needed = [];
        for (var piece = GetPiece(first); piece <= GetPiece(last); piece++)
        {
            if (Find(Math.Min(last, (piece + 1) * PieceSize)) is not null)
            {
                continue;
            }

            if (!reads.TryGetValue(piece, out var running))
            {
                running = ReadPieceAsync(piece);
                if (!running.IsCompleted)
                {
                    reads.Add(piece, running);
                }
            }

            needed.Add(running);
        }

        return Task.WhenAll(needed);
    }

    private static int GetPiece(int number) => (number - 1) / PieceSize;

    private async Task ReadPieceAsync(int piece)
    {
        try
        {
            var answer = await read((piece * PieceSize) + 1);
            pieces[piece] = answer.Items;
            while (pieces.Count > MaxPieces)
            {
                pieces.Remove(pieces.Keys.MaxBy(key => Math.Abs(key - center)));
            }
        }
        finally
        {
            reads.Remove(piece);
        }
    }
}
