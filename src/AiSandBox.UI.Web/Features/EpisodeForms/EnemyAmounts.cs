using AiSandBox.Api.Dtos;
using AiSandBox.SharedKernel;
using AiSandBox.UI.Web.Shell;

namespace AiSandBox.UI.Web.Features.EpisodeForms;

/// <summary>
/// How the number of the enemies is set: the rules, the requests and the texts of all forms. The number itself comes only from
/// <see cref="EnemyAmount"/>, as in Host.
/// </summary>
internal static class EnemyAmounts
{
    public const string WayLabel = "Enemies: the way";

    public const string ValueLabel = "Enemies: the value";

    /// <param name="name">Of the API. Null: a fixed number.</param>
    public static EnemyWay GetWay(string? name) => name is null ? EnemyWay.FixedNumber : Enum.Parse<EnemyWay>(name, ignoreCase: true);

    /// <summary>What was set. Null on a ready map, which has only its number.</summary>
    public static EnemyAmount? Get(EnemiesDto enemies) =>
        enemies.Way is null ? null : new EnemyAmount(GetWay(enemies.Way), enemies.Value ?? enemies.Count ?? 0);

    /// <summary>What was sent. Nothing: no enemies.</summary>
    public static EnemyAmount Get(EnemySettingsDto? sent) => new(GetWay(sent?.Way), sent?.Value ?? sent?.Count ?? 0);

    /// <summary>Only the way and the value. A fixed number is sent without its way, which Host does not need.</summary>
    public static EnemySettingsDto ToDto(EnemyWay way, decimal? value) => way == EnemyWay.FixedNumber
        ? new EnemySettingsDto { Count = value is >= int.MinValue and <= int.MaxValue ? (int)value : null }
        : new EnemySettingsDto { Way = way.ToString(), Value = value };

    /// <summary>The path of the value in an error of Host.</summary>
    public static string GetField(EnemyWay way) => way == EnemyWay.FixedNumber ? "enemies.count" : "enemies.value";

    /// <summary>0 to 50, at most 2 decimals</summary>
    public static string GetHint(EnemyOptionsDto options, EnemyWay way, bool needsEnemies = false) => way == EnemyWay.FixedNumber
        ? LimitTexts.GetHint(GetLimitsOfCount(options, needsEnemies))
        : $"{(needsEnemies ? $"Above 0, up to {Show(options.Value.Max)}" : LimitTexts.GetHint(options.Value))}, "
            + $"at most {options.ValueDecimals} decimals";

    /// <summary>What is wrong with a value on every map. Null: nothing.</summary>
    /// <param name="options">The limits.</param>
    /// <param name="way">What the value means.</param>
    /// <param name="value">Empty is an error.</param>
    /// <param name="needsEnemies">0 is an error.</param>
    public static string? GetError(EnemyOptionsDto options, EnemyWay way, decimal? value, bool needsEnemies = false)
    {
        if (way == EnemyWay.FixedNumber)
        {
            return LimitTexts.GetErrorOfRequired(GetLimitsOfCount(options, needsEnemies), value)
                ?? (value % 1 != 0 ? "Must be a whole number." : null);
        }

        return needsEnemies && value == 0
            ? "Must be more than 0."
            : LimitTexts.GetErrorOfRequired(options.Value, value) ?? LimitTexts.GetErrorOfDecimals(options.ValueDecimals, value);
    }

    /// <summary>The number on a map of this size. Null while the value is not valid. Can be more than are possible.</summary>
    /// <param name="options">The limits.</param>
    /// <param name="way">What the value means.</param>
    /// <param name="value">As it stands in the field.</param>
    /// <param name="width">Null when it is not valid: then only a fixed number is known.</param>
    /// <param name="height">As the width.</param>
    public static int? GetCount(EnemyOptionsDto options, EnemyWay way, decimal? value, int? width, int? height) =>
        GetError(options, way, value) is null && (way == EnemyWay.FixedNumber || (width is not null && height is not null))
            ? new EnemyAmount(way, value!.Value).GetCount(width ?? 0, height ?? 0)
            : null;

    /// <summary>What is wrong with a valid value on a map of this size. Null: nothing.</summary>
    /// <param name="amount">The way and the value.</param>
    /// <param name="width">Within the limits.</param>
    /// <param name="height">Within the limits.</param>
    /// <param name="map">Where: <c>on a map</c>, <c>in stage 3</c>.</param>
    public static string? GetErrorOfNumber(EnemyAmount amount, int width, int height, string map) =>
        amount.GetCount(width, height) is var count and > EnemyAmount.MaxCount
            ? $"Gives {Format.Count(count)} enemies {map} with {width}x{height}, but at most {EnemyAmount.MaxCount} are possible. "
                + $"The largest value there is {Show(amount.GetLargestValue(width, height))}."
            : null;

    public static string GetName(EnemyWay way) => way switch
    {
        EnemyWay.FixedNumber => "Fixed number",
        EnemyWay.PercentOfCells => "% of cells",
        EnemyWay.Per10x10ByArea => "Per 10x10, by area",
        EnemyWay.Per10x10BySide => "Per 10x10, by side",
        _ => way.ToString(),
    };

    /// <summary>
    /// <c>3 enemies</c>, <c>3% of cells</c>, <c>3 per 10x10 by area</c>, <c>3 per 10x10 by side</c>. The value 0 is the same in every
    /// way: <c>no enemies</c>.
    /// </summary>
    public static string GetText(EnemyAmount amount) => amount switch
    {
        { Value: 0 } => "no enemies",
        { Way: EnemyWay.PercentOfCells } => $"{Show(amount.Value)}% of cells",
        { Way: EnemyWay.Per10x10ByArea } => $"{Show(amount.Value)} per 10x10 by area",
        { Way: EnemyWay.Per10x10BySide } => $"{Show(amount.Value)} per 10x10 by side",
        _ => GetText((int)amount.Value),
    };

    /// <summary><c>1 enemy</c>, <c>9 enemies</c></summary>
    public static string GetText(int count) => $"{Format.Count(count)} {(count == 1 ? "enemy" : "enemies")}";

    private static LimitsDto GetLimitsOfCount(EnemyOptionsDto options, bool needsEnemies) =>
        needsEnemies ? options.Count with { Min = Math.Max(1, options.Count.Min) } : options.Count;

    private static string Show(decimal value) => value.ToString("0.##", Format.Culture);
}
