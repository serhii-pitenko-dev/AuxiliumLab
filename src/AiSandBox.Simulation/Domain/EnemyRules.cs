using AiSandBox.SharedKernel;
using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.Domain;

/// <summary>
/// How the number of the enemies is set, and the rules that need the number: the calculated one of a generated map, the real one
/// of a ready map.
/// </summary>
internal static class EnemyRules
{
    /// <summary>The settings have the names that a request has for them, so the user finds the field.</summary>
    private const string Way = $"{nameof(TrainingSettings.Enemies)}.Way";

    /// <exception cref="InvalidEpisodeSetupException">All actors together could make too many steps.</exception>
    public static void CheckSteps(int maxTurns, int heroSpeed, int enemyCount, int enemySpeed)
    {
        var steps = maxTurns * (heroSpeed + (enemyCount * enemySpeed));
        if (steps > EpisodeLimits.MaxEpisodeSteps)
        {
            throw new InvalidEpisodeSetupException(
                nameof(EpisodeSetup.MaxTurns),
                $"MaxTurns is {maxTurns}, which gives {steps} steps of all actors, but at most "
                + $"{EpisodeLimits.MaxEpisodeSteps} are possible.");
        }
    }

    /// <summary>The name of the setting with the value: a fixed number has one of its own.</summary>
    public static string GetSettingOfValue(EnemyAmount amount) =>
        $"{nameof(TrainingSettings.Enemies)}.{(amount.Way == EnemyWay.FixedNumber ? "Count" : "Value")}";

    /// <exception cref="InvalidEpisodeSetupException">The way is unknown, or it cannot have this value on any map.</exception>
    public static void CheckAmount(EnemyAmount amount)
    {
        if (!Enum.IsDefined(amount.Way))
        {
            throw Invalid(Way, $"is {amount.Way}, but must be one of: {string.Join(", ", Enum.GetNames<EnemyWay>())}");
        }

        var setting = GetSettingOfValue(amount);
        if (amount.Value is < 0 or > EnemyAmount.MaxValue)
        {
            throw Invalid(
                setting, FormattableString.Invariant($"is {amount.Value}, but must be from 0 to {EnemyAmount.MaxValue}"));
        }

        var decimals = EnemyAmount.GetDecimals(amount.Way);
        if (decimal.Round(amount.Value, decimals) != amount.Value)
        {
            throw Invalid(
                setting, FormattableString.Invariant($"is {amount.Value}, but can have at most {decimals} decimals"));
        }
    }

    /// <param name="amount">A checked one.</param>
    /// <param name="width">Within the limits.</param>
    /// <param name="height">Within the limits.</param>
    /// <param name="map">What the message calls the map.</param>
    /// <exception cref="InvalidEpisodeSetupException">The map would get too many enemies.</exception>
    public static void CheckNumber(EnemyAmount amount, int width, int height, string map)
    {
        var count = amount.GetCount(width, height);
        if (count > EpisodeLimits.MaxEnemies)
        {
            var largest = amount.GetLargestValue(width, height);
            throw Invalid(
                GetSettingOfValue(amount),
                FormattableString.Invariant($"is {amount.Value:0.##}, which gives {count} enemies on {map} with {width}x{height}, ")
                + FormattableString.Invariant(
                    $"but at most {EpisodeLimits.MaxEnemies} are possible. The largest value there is {largest:0.##}"));
        }
    }

    /// <exception cref="InvalidEpisodeSetupException">The setting is given with a ready map, which has its own enemies.</exception>
    public static void CheckIsOmitted(EnemyAmount? amount)
    {
        if (amount is not null)
        {
            throw Invalid(Way, "must not be given: the enemies are those of the ready map");
        }
    }

    /// <summary>Whether there are enemies on generated maps. Also for settings that are not checked yet.</summary>
    public static bool HasEnemies(MapSettings map, EnemyAmount? amount) => (amount?.Value ?? map.EnemyCount) > 0;

    /// <summary>
    /// The map with the number that follows from the setting. Without a setting the number of the map is a fixed one; its limits
    /// are checked with those of the map.
    /// </summary>
    /// <exception cref="InvalidEpisodeSetupException">The setting is not valid, or not possible on this map.</exception>
    public static (MapSettings Map, EnemyAmount Amount) Calculate(MapSettings map, EnemyAmount? amount)
    {
        if (amount is null)
        {
            return (map, EnemyAmount.Fixed(map.EnemyCount));
        }

        CheckAmount(amount);
        EpisodeSetupValidator.CheckSize(map);
        CheckNumber(amount, map.Width, map.Height, "a map");
        return (map with { EnemyCount = amount.GetCount(map.Width, map.Height) }, amount);
    }

    /// <summary>What is saved: without enemies their other settings have no effect and get their defaults.</summary>
    /// <param name="map">With the calculated number.</param>
    /// <param name="enemies">What they have in common.</param>
    public static (MapSettings Map, EnemySettings Enemies) ToSaved(MapSettings map, EnemySettings enemies) =>
        map.EnemyCount > 0
            ? (map, enemies)
            : (map with { EnemyDistance = new MapSettings().EnemyDistance }, new EnemySettings());

    public static int CountEnemies(this WorldState state) => state.Objects.Count(item => item.Kind == GridObjectKind.Enemy);

    private static InvalidEpisodeSetupException Invalid(string setting, string problem) => new(setting, $"{setting} {problem}.");
}
