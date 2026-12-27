using AiSandBox.SharedKernel;
using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Tests.Shared;

internal static class TrainingDefaults
{
    /// <summary>The defaults of a mode, with a fixed number of enemies in every stage.</summary>
    public static TrainingSettings Get(LearningMode learns, int enemies) => Get(learns, EnemyAmount.Fixed(enemies));

    /// <summary>The defaults of a mode, with enemies that are set in this way.</summary>
    public static TrainingSettings Get(LearningMode learns, EnemyAmount enemies)
    {
        var defaults = TrainingSettings.GetDefaults(learns, hasEnemies: enemies.Value > 0);
        return defaults with { Enemies = defaults.Enemies with { Amount = enemies } };
    }
}
