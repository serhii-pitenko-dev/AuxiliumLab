using AiSandBox.SharedKernel;

namespace AiSandBox.Simulation.Contracts;

/// <summary>
/// The enemies of a training. Without enemies the other settings have no effect: they must be within their limits and are saved
/// as the defaults.
/// </summary>
public sealed record TrainingEnemySettings
{
    /// <summary>
    /// How the number in a stage with enemies follows from the size of its map, unless the stage has a number of its own (see
    /// <see cref="TrainingStageSettings.EnemyCount"/>). At most 50 in each, and as many as have room. Above 0 when they learn.
    /// </summary>
    public EnemyAmount Amount { get; init; } = EnemyAmount.Fixed(0);

    /// <summary>The fixed number for all stages, null in the other ways. Always that of <see cref="Amount"/>.</summary>
    public int? Count
    {
        get => Amount.Way == EnemyWay.FixedNumber ? (int)Amount.Value : null;

        // For EF Core, which has a column for it.
        private init => _ = value;
    }

    /// <summary>See <see cref="MapSettings.EnemyDistance"/>. Smaller than the width of every stage with enemies.</summary>
    public int Distance { get; init; } = new MapSettings().EnemyDistance;

    /// <summary>The number of steps in a turn, 1 to 10.</summary>
    public int Speed { get; init; } = new EnemySettings().Speed;

    /// <summary>
    /// In cells. 1 to 10 when they learn; their model can play only with this one. Otherwise as in
    /// <see cref="EnemySettings.VisionRadius"/>.
    /// </summary>
    public int VisionRadius { get; init; } = new EnemySettings().VisionRadius;

    /// <summary>One of <see cref="SideBrains"/> of the enemies. Null when they learn, and without enemies.</summary>
    public BrainKind? Brain { get; init; }

    /// <summary>The id of the training whose model of the enemies plays. Null with every other brain.</summary>
    public long? ModelId { get; init; }
}
