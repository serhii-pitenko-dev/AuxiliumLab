namespace AiSandBox.Simulation.Contracts;

/// <summary>What the values of <see cref="LearningMode"/> mean.</summary>
public static class LearningModes
{
    /// <summary>Those that a training can be started with. The others are only known until now.</summary>
    public static IReadOnlyList<LearningMode> Available { get; } =
        Array.AsReadOnly([LearningMode.Hero, LearningMode.Enemies, LearningMode.BothInTurns]);

    public static bool Learns(this LearningMode mode, ActorSide side) => mode switch
    {
        LearningMode.Hero => side == ActorSide.Hero,
        LearningMode.Enemies => side == ActorSide.Enemy,
        LearningMode.BothInTurns or LearningMode.BothAtOnce => true,
        _ => throw new ArgumentOutOfRangeException(nameof(mode), mode, "Unknown mode."),
    };

    /// <summary>The sides that learn, the hero first.</summary>
    public static IReadOnlyList<ActorSide> GetSides(this LearningMode mode) =>
        [.. new[] { ActorSide.Hero, ActorSide.Enemy }.Where(side => mode.Learns(side))];

    /// <summary>There is at least one enemy, and every stage has the enemies.</summary>
    public static bool NeedsEnemies(this LearningMode mode) => mode.Learns(ActorSide.Enemy);

    /// <summary>Both sides learn, so Host plays nobody.</summary>
    public static bool IsJoint(this LearningMode mode) => mode.GetSides().Count > 1;
}
