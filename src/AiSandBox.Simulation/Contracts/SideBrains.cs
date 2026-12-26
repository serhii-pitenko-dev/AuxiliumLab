namespace AiSandBox.Simulation.Contracts;

/// <summary>The one table of the brains that can play a side.</summary>
public static class SideBrains
{
    private static readonly IReadOnlyList<BrainKind> OfHero =
        Array.AsReadOnly([BrainKind.Random, BrainKind.GoRight, BrainKind.TrainedModel]);

    private static readonly IReadOnlyList<BrainKind> OfEnemies =
        Array.AsReadOnly([BrainKind.Random, BrainKind.Chaser, BrainKind.TrainedModel]);

    public static IReadOnlyList<BrainKind> Get(ActorSide side) => side switch
    {
        ActorSide.Hero => OfHero,
        ActorSide.Enemy => OfEnemies,
        _ => throw new ArgumentOutOfRangeException(nameof(side), side, "Unknown side."),
    };
}
