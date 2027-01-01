using AiSandBox.Api.Dtos;
using AiSandBox.SharedKernel;
using AiSandBox.UI.Web.Shell;

namespace AiSandBox.UI.Web.Features.EpisodeForms;

/// <summary>
/// How many enemies can be asked for on a generated map, in the words of all forms. The number comes only from
/// <see cref="EnemyAmount.GetLimit"/>, as in Host.
/// </summary>
public sealed class EnemyRoom
{
    private readonly int width;
    private readonly int height;

    /// <summary>Of the enemies to the hero. Null while it or the block share is not valid.</summary>
    private readonly int? distance;

    /// <param name="width">Within its limits.</param>
    /// <param name="height">Within its limits.</param>
    /// <param name="distances">The limits of the distance.</param>
    /// <param name="distance">As it stands in the field.</param>
    /// <param name="blockShares">The limits of the block share.</param>
    /// <param name="blockSharePercent">As it stands in the field.</param>
    public EnemyRoom(int width, int height, LimitsDto distances, int? distance, LimitsDto blockShares, int? blockSharePercent)
    {
        (this.width, this.height) = (width, height);
        if (LimitTexts.GetErrorOfRequired(distances, distance) is null
            && LimitTexts.GetErrorOfRequired(blockShares, blockSharePercent) is null)
        {
            this.distance = distance;
            Limit = EnemyAmount.GetLimit(width, height, distance!.Value, blockSharePercent!.Value);
        }
    }

    /// <summary>The most enemies. While the distance or the block share is not valid, only the limit of every map is known.</summary>
    public int Limit { get; } = EnemyAmount.MaxCount;

    /// <summary><c>at most 44</c>. Null while it is not known.</summary>
    public string? Hint => distance is null ? null : Limit == 0 ? "no enemy fits" : $"at most {Limit}";

    /// <summary>What is wrong with a valid value of a form. Null: nothing.</summary>
    /// <param name="amount">The way and the value.</param>
    /// <param name="map">Where: <c>on a map</c>, <c>in stage 3</c>.</param>
    public string? GetError(EnemyAmount amount, string map)
    {
        var count = amount.GetCount(width, height);
        if (count <= Limit)
        {
            return null;
        }

        var given = $"Gives {EnemyAmounts.GetText(count)} {map} with {width}x{height}, but ";
        return Limit == 0
            ? $"{given}no enemy fits there at the distance {distance} from the hero."
            : $"{given}at most {Limit} are possible. The largest value there is {EnemyAmounts.Show(GetLargestValue(amount))}.";
    }

    /// <summary>The same for the number of one stage, which stands in its row: in few words.</summary>
    public string? GetErrorOfTyped(int count) =>
        count <= Limit ? null : Limit == 0 ? "No enemy fits at this distance." : $"At most {Limit} are possible.";

    /// <summary>Of the way of <paramref name="amount"/>.</summary>
    public decimal GetLargestValue(EnemyAmount amount) => amount.GetLargestValue(width, height, Limit);
}
