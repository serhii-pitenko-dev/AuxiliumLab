namespace AiSandBox.Simulation.Contracts;

/// <summary>
/// The versions of the input of a model. A model works only with the one it was trained with. Whoever changes an input makes a
/// new version; the old ones stay, because saved models play with them.
/// </summary>
public static class ModelInputVersion
{
    /// <summary>Of a training without enemies. Only for the hero, who does not see enemies with it.</summary>
    public const int WithoutEnemies = 1;

    /// <summary>Of a training with enemies, for both sides, also in its stages without enemies.</summary>
    public const int WithEnemies = 2;
}
