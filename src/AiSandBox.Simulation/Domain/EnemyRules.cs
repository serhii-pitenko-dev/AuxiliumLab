using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.Domain;

/// <summary>The rules that need the number of the enemies: the set one of a generated map, the real one of a ready map.</summary>
internal static class EnemyRules
{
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

    /// <summary>What is saved: without enemies their other settings have no effect and get their defaults.</summary>
    /// <param name="map">Null with a ready map.</param>
    public static (MapSettings? Map, EnemySettings Enemies) ToSaved(MapSettings? map, EnemySettings enemies, int enemyCount) =>
        enemyCount > 0
            ? (map, enemies)
            : (map is null ? null : map with { EnemyDistance = new MapSettings().EnemyDistance }, new EnemySettings());

    public static int CountEnemies(this WorldState state) => state.Objects.Count(item => item.Kind == GridObjectKind.Enemy);
}
