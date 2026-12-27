using AiSandBox.SharedKernel;

namespace AiSandBox.UI.Web.Features.EpisodeForms;

/// <summary>
/// Words for the names of the code that Host uses. In the open list of a form with a short explanation, everywhere else without. A
/// name that is not known is shown as it is. Only for these values: a model or a preset has the name that the user gave it.
/// </summary>
internal static class NameTexts
{
    private static readonly Dictionary<string, (string Name, string Explanation)> Modes = new(StringComparer.Ordinal)
    {
        ["Hero"] = ("Hero", "only the hero learns"),
        ["Enemies"] = ("Enemies", "only the enemies learn"),
        ["BothInTurns"] = ("Both in turns", "one learns, the other waits"),
        ["BothAtOnce"] = ("Both at once", "both learn in the same games"),
    };

    private static readonly Dictionary<string, (string Name, string Explanation)> Brains = new(StringComparer.Ordinal)
    {
        ["Random"] = ("Random", "every step by chance"),
        ["GoRight"] = ("Go right", "looks for the exit on the right"),
        ["Chaser"] = ("Chaser", "goes to the hero when it sees it"),
    };

    private static readonly Dictionary<EnemyWay, (string Name, string Explanation)> Ways = new()
    {
        [EnemyWay.FixedNumber] = ("Fixed number", "the same on every map"),
        [EnemyWay.PercentOfCells] = ("% of cells", "a share of the whole map"),
        [EnemyWay.Per10x10ByArea] = ("Per 10x10, by area", "2 x the side: 4 x as many"),
        [EnemyWay.Per10x10BySide] = ("Per 10x10, by side", "2 x the side: 2 x as many"),
    };

    /// <param name="learns">Who learns in a training.</param>
    public static string GetMode(string learns) => GetName(Modes, learns);

    /// <inheritdoc cref="GetMode"/>
    public static string GetModeInList(string learns) => GetEntry(Modes, learns);

    /// <param name="brain">Of the hero or of the enemies, not the name of a model.</param>
    public static string GetBrain(string brain) => GetName(Brains, brain);

    /// <inheritdoc cref="GetBrain"/>
    public static string GetBrainInList(string brain) => GetEntry(Brains, brain);

    public static string GetWay(EnemyWay way) => GetName(Ways, way);

    public static string GetWayInList(EnemyWay way) => GetEntry(Ways, way);

    private static string GetName<T>(Dictionary<T, (string Name, string Explanation)> texts, T value)
        where T : notnull =>
        texts.TryGetValue(value, out var text) ? text.Name : $"{value}";

    private static string GetEntry<T>(Dictionary<T, (string Name, string Explanation)> texts, T value)
        where T : notnull =>
        texts.TryGetValue(value, out var text) ? $"{text.Name} ({text.Explanation})" : $"{value}";
}
