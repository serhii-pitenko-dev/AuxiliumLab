using AiSandBox.Api.Dtos;

namespace AiSandBox.UI.Web.Features.Sandbox.Player;

/// <summary>
/// Some cells of a map, one bit for each cell. It does not change: another set is another object, and a change that changes
/// nothing gives the same one, so a layer of the drawing knows that it can stay as it is.
/// </summary>
public sealed class CellSet
{
    private const int BitsOfAPart = 64;

    private readonly int width;
    private readonly int height;
    private readonly ulong[] parts;

    /// <summary>No cells.</summary>
    /// <param name="width">Of the map.</param>
    /// <param name="height">Of the map.</param>
    internal CellSet(int width, int height)
        : this(width, height, new ulong[((width * height) + BitsOfAPart - 1) / BitsOfAPart])
    {
    }

    private CellSet(int width, int height, ulong[] parts)
    {
        this.width = width;
        this.height = height;
        this.parts = parts;
    }

    /// <summary>These cells too. The same object when it has them all.</summary>
    internal CellSet With(IEnumerable<CellRunDto> runs) => Change(runs, isIn: true);

    /// <summary>All but these cells. The same object when it has none of them.</summary>
    internal CellSet Without(IEnumerable<CellRunDto> runs) => Change(runs, isIn: false);

    /// <summary>The cells by row and column, in runs that are as long as possible.</summary>
    internal IEnumerable<CellRunDto> GetRuns()
    {
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                if (!Has(parts, x, y))
                {
                    continue;
                }

                var from = x;
                while (x + 1 < width && Has(parts, x + 1, y))
                {
                    x++;
                }

                yield return new CellRunDto(y, from, x);
            }
        }
    }

    private CellSet Change(IEnumerable<CellRunDto> runs, bool isIn)
    {
        ulong[]? changed = null;
        foreach (var run in runs)
        {
            for (var x = run.From; x <= run.To; x++)
            {
                if (Has(changed ?? parts, x, run.Y) != isIn)
                {
                    changed ??= [.. parts];
                    var (part, bit) = Math.DivRem((run.Y * width) + x, BitsOfAPart);
                    changed[part] ^= 1UL << bit;
                }
            }
        }

        return changed is null ? this : new CellSet(width, height, changed);
    }

    private bool Has(ulong[] cells, int x, int y)
    {
        var (part, bit) = Math.DivRem((y * width) + x, BitsOfAPart);
        return ((cells[part] >> bit) & 1) != 0;
    }
}
