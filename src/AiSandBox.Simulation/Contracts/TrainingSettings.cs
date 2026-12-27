namespace AiSandBox.Simulation.Contracts;

/// <summary>
/// What all stages of a training have in common. The limits are <see cref="TrainingLimits"/>. An optional setting is null exactly
/// when it has no meaning in this training; <see cref="GetDefaults"/> is the only table of it. The defaults of the properties are
/// those of a training of the hero without enemies.
/// </summary>
public sealed record TrainingSettings
{
    /// <summary>
    /// What marks a stage without enemies in a training with them, see <see cref="GetThreshold"/>. No default and no setting: it is
    /// used whenever a training is read, so another number would change the marks of old trainings too.
    /// </summary>
    public const int ThresholdPercentWithoutEnemies = 80;

    private const int DefaultThresholdPercent = 55;
    private const int DefaultThresholdPercentWithEnemies = 30;
    private const int DefaultLearningsPerPhase = 3;

    public LearningMode Learns { get; init; } = LearningMode.Hero;

    /// <summary>
    /// After how many learnings the sides change, 1 to 100. The hero begins, and the count goes on over the stages. Null unless
    /// they learn in turns.
    /// </summary>
    public int? LearningsPerPhase { get; init; }

    /// <summary>Whole percent, see <see cref="MapSettings.BlockSharePercent"/>.</summary>
    public int BlockSharePercent { get; init; } = 20;

    /// <summary>The number of steps in a turn of the hero, 1 to 10.</summary>
    public int ActorSpeed { get; init; } = EpisodeSetup.DefaultActorSpeed;

    /// <summary>
    /// Of the hero, in cells. 1 to 10 when it learns; its model can play only with this one. Otherwise as in
    /// <see cref="EpisodeSetup.VisionRadius"/>.
    /// </summary>
    public int VisionRadius { get; init; } = EpisodeSetup.DefaultVisionRadius;

    /// <summary>Of the hero, one of its <see cref="SideBrains"/>. Null when it learns.</summary>
    public BrainKind? ActorBrain { get; init; }

    /// <summary>The id of the training whose model of the hero plays. Null with every other brain.</summary>
    public long? ModelId { get; init; }

    public TrainingEnemySettings Enemies { get; init; } = new();

    /// <summary>For the hero that reaches the exit: 0.1 to 100, at most 2 decimals. Null when it does not learn.</summary>
    public decimal? ExitReward { get; init; } = 1;

    /// <summary>
    /// For the hero that is caught: -100 to 0, at most 2 decimals. Null when it does not learn, and without enemies.
    /// </summary>
    public decimal? CaughtPenalty { get; init; }

    /// <summary>
    /// For the steps of the hero in a whole episode: -100 to 0, at most 2 decimals. Null when it does not learn.
    /// </summary>
    public decimal? Penalty { get; init; } = -1;

    /// <summary>Null when the enemies do not learn.</summary>
    public EnemyRewardSettings? EnemyRewards { get; init; }

    /// <summary>
    /// The success that a stage must have, in whole percent, 1 to 100: found exits when the hero learns, catches when the enemies
    /// learn. In a training with enemies only of its stages with them, see <see cref="GetThreshold"/>. Null when both sides learn.
    /// </summary>
    public int? ThresholdPercent { get; init; } = DefaultThresholdPercent;

    /// <summary>The defaults of a training. An optional setting is null in them exactly when it must be null.</summary>
    public static TrainingSettings GetDefaults(LearningMode learns, int enemyCount)
    {
        var heroLearns = learns.Learns(ActorSide.Hero);
        var enemiesLearn = learns.Learns(ActorSide.Enemy);
        var hasEnemies = enemyCount > 0;
        return new TrainingSettings
        {
            Learns = learns,
            LearningsPerPhase = learns == LearningMode.BothInTurns ? DefaultLearningsPerPhase : null,
            ActorBrain = heroLearns ? null : BrainKind.GoRight,
            Enemies = new TrainingEnemySettings
            {
                Count = enemyCount,
                Brain = enemiesLearn || !hasEnemies ? null : new EnemySettings().Brain,
            },
            ExitReward = heroLearns ? 1 : null,
            CaughtPenalty = heroLearns && hasEnemies ? -1 : null,
            Penalty = heroLearns ? -1 : null,
            EnemyRewards = enemiesLearn ? new EnemyRewardSettings() : null,
            ThresholdPercent = learns.IsJoint() ? null
                : hasEnemies ? DefaultThresholdPercentWithEnemies : DefaultThresholdPercent,
        };
    }

    /// <summary>What <see cref="ThresholdPercent"/> is for one of the stages. Null when both sides learn.</summary>
    public int? GetThreshold(TrainingStageSettings stage) =>
        Enemies.Count > 0 && !stage.WithEnemies && !Learns.IsJoint() ? ThresholdPercentWithoutEnemies : ThresholdPercent;

    public int GetSpeed(ActorSide side) => side == ActorSide.Hero ? ActorSpeed : Enemies.Speed;

    public int GetVisionRadius(ActorSide side) => side == ActorSide.Hero ? VisionRadius : Enemies.VisionRadius;

    /// <summary>The most steps of all actors in one turn of a stage.</summary>
    public int GetStepsPerTurn(bool withEnemies) => ActorSpeed + (withEnemies ? Enemies.Count * Enemies.Speed : 0);

    /// <summary>The version of the input, the same in all stages.</summary>
    public int GetInputVersion() => Enemies.Count > 0 ? ModelInputVersion.WithEnemies : ModelInputVersion.WithoutEnemies;
}
