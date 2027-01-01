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

    /// <summary>The most enemies that the map has room for.</summary>
    /// <param name="map">Within the limits. Its own number does not count.</param>
    public static int GetLimit(MapSettings map) =>
        EnemyAmount.GetLimit(map.Width, map.Height, map.EnemyDistance, map.BlockSharePercent);

    /// <summary>Only for what is new: what was saved before this rule plays on, with the enemies that find a place.</summary>
    /// <param name="amount">A checked one.</param>
    /// <param name="map">Within the limits. Its own number does not count.</param>
    /// <param name="name">What the message calls the map.</param>
    /// <param name="setting">The name of the one with the value.</param>
    /// <exception cref="InvalidEpisodeSetupException">The map would get more enemies than it has room for.</exception>
    public static void CheckNumber(EnemyAmount amount, MapSettings map, string name, string setting)
    {
        var count = amount.GetCount(map.Width, map.Height);
        var limit = GetLimit(map);
        if (count > limit)
        {
            var problem = FormattableString.Invariant(
                $"is {amount.Value:0.##}, which gives {count} {(count == 1 ? "enemy" : "enemies")} on {name} with {map.Width}x{map.Height}, but ");
            throw Invalid(
                setting,
                problem + (limit == 0
                    ? $"no enemy fits there at the distance {map.EnemyDistance} from the hero"
                    : FormattableString.Invariant(
                        $"at most {limit} are possible. The largest value there is {amount.GetLargestValue(map.Width, map.Height, limit):0.##}")));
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
    /// The map with the number that follows from the setting, for new work: the map must have room for it. Without a setting the
    /// number of the map is a fixed one.
    /// </summary>
    /// <exception cref="InvalidEpisodeSetupException">
    /// The map or the setting is not valid, or the map has no room for so many enemies.
    /// </exception>
    public static (MapSettings Map, EnemyAmount Amount) Calculate(MapSettings map, EnemyAmount? amount)
    {
        string setting;
        if (amount is null)
        {
            EpisodeSetupValidator.CheckEnemyCount(map);
            (amount, setting) = (EnemyAmount.Fixed(map.EnemyCount), nameof(MapSettings.EnemyCount));
        }
        else
        {
            CheckAmount(amount);
            setting = GetSettingOfValue(amount);
        }

        EpisodeSetupValidator.CheckMap(map);
        CheckNumber(amount, map, "a map", setting);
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
