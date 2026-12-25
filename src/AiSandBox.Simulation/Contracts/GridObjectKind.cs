namespace AiSandBox.Simulation.Contracts;

public enum GridObjectKind
{
    Block = 1,
    Exit = 2,

    /// <summary>The hero: the actor that looks for the exit.</summary>
    Actor = 3,

    /// <summary>An actor that catches the hero.</summary>
    Enemy = 4,
}
