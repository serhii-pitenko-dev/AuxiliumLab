namespace AiSandBox.Simulation.Contracts;

public enum BrainKind
{
    Random = 1,

    /// <summary>Goes right, around blocks, and to the exit when it has seen it.</summary>
    GoRight = 2,
}
