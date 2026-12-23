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
    private readonly Dictionary<int, Task<IReadOnlyList<ViewedStepDto>>> reads = [];

    private int center;

    public int Count => pieces.Values.Sum(piece => piece.Count);

    public ViewedStepDto? Find(int number) =>
        pieces.TryGetValue(GetPiece(number), out var piece) && (number - 1) % PieceSize < piece.Count
            ? piece[(number - 1) % PieceSize]
            : null;

    /// <summary>
    /// Gives these steps and reads what is missing of them. The answer does not depend on what is still kept at the end of the
    /// read: another call can have needed the place meanwhile.
    /// </summary>
    public async Task<IEnumerable<ViewedStepDto>> ReadAsync(int first, int last)
    {
        center = GetPiece((first + last) / 2);
        var needed = Enumerable.Range(GetPiece(first), GetPiece(last) - GetPiece(first) + 1)
            .Select(piece => GetAsync(piece, Math.Min(last, (piece + 1) * PieceSize)));
        var found = await Task.WhenAll(needed);
        return found.SelectMany(steps => steps).Where(step => step.Number >= first && step.Number <= last);
    }

    private static int GetPiece(int number) => (number - 1) / PieceSize;

    /// <summary>
    /// The piece at least up to a step that Host has played. A piece of a live run can have been asked for before that; then
    /// it is read again.
    /// </summary>
    private async Task<IReadOnlyList<ViewedStepDto>> GetAsync(int piece, int last)
    {
        while (Find(last) is null)
        {
            if (!reads.TryGetValue(piece, out var running))
            {
                running = ReadPieceAsync(piece);
                if (!running.IsCompleted)
                {
                    reads.Add(piece, running);
                }

                return await running;
            }

            var answer = await running;
            if (answer.Count >= last - (piece * PieceSize))
            {
                return answer;
            }
        }

        return pieces[piece];
    }

    private async Task<IReadOnlyList<ViewedStepDto>> ReadPieceAsync(int piece)
    {
        try
        {
            var answer = await read((piece * PieceSize) + 1);
            pieces[piece] = answer.Items;
            while (pieces.Count > MaxPieces)
            {
                pieces.Remove(pieces.Keys.MaxBy(key => Math.Abs(key - center)));
            }

            return answer.Items;
        }
        finally
        {
            reads.Remove(piece);
        }
    }
}
