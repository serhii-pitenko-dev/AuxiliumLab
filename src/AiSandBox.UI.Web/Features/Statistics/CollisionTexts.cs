using AiSandBox.Api.Dtos;
using AiSandBox.UI.Web.Shell;

namespace AiSandBox.UI.Web.Features.Statistics;

/// <summary>
/// The names of the figures of blocked steps and collisions, what they mean, and their values. The same on all pages.
/// </summary>
internal static class CollisionTexts
{
    public const string BlockedSteps = "Blocked steps";
    public const string WalkedIntoEnemy = "Walked into an enemy";
    public const string EnemiesInEachOthersWay = "Enemies in each other's way";

    public const string NotRecorded = "not recorded, because it was played before this was counted";
    public const string NoCaughtEpisode = "no caught episode";
    public const string NoEnemies = "no enemies";
    public const string NoEnemySteps = "no steps of enemies";

    /// <summary>What a figure means. Null for all others.</summary>
    /// <param name="name">Of the figure.</param>
    public static string? GetExplanation(string name) => name switch
    {
        BlockedSteps =>
            "The share of the steps of the hero that ran into a wall or over the edge. An enemy never blocks the hero.",
        WalkedIntoEnemy =>
            "The share of the caught episodes that the hero ended itself: it stepped into the cell of an enemy that it saw. "
            + "A model that was trained without enemies does not get them as input, so it cannot avoid them.",
        EnemiesInEachOthersWay => "The share of the steps of all enemies that were blocked by another enemy.",
        _ => null,
    };

    /// <param name="share">Null when it was not recorded.</param>
    /// <param name="noValue">Why there is nothing to divide by.</param>
    /// <param name="suffix">Follows the numbers behind the value.</param>
    public static FigureText GetBlockedSteps(CountedShareDto? share, string noValue, string suffix = "") =>
        Get(share, "steps of the hero", noValue, suffix);

    /// <inheritdoc cref="GetBlockedSteps"/>
    public static FigureText GetWalkedIntoEnemy(CountedShareDto? share, string noValue, string suffix = "") =>
        Get(share, "caught episodes", noValue, suffix);

    /// <inheritdoc cref="GetBlockedSteps"/>
    public static FigureText GetEnemiesInEachOthersWay(CountedShareDto? share, string noValue, string suffix = "") =>
        Get(share, "steps of enemies", noValue, suffix);

    private static FigureText Get(CountedShareDto? share, string what, string noValue, string suffix) => share switch
    {
        null => new FigureText(Format.None, NotRecorded),
        { Value: { } value } => new FigureText(
            Format.Percent(value), Detail: $"{Format.Count(share.Count)} of {Format.Count(share.Of)} {what}{suffix}"),
        _ => new FigureText(Format.None, noValue),
    };
}
