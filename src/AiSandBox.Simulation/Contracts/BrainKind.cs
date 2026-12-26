namespace AiSandBox.Simulation.Contracts;

public enum BrainKind
{
    Random = 1,

    /// <summary>Goes right, around blocks, and to the exit when it has seen it.</summary>
    GoRight = 2,

    /// <summary>A model of a training. Needs <see cref="EpisodeSetup.Model"/> or <see cref="EpisodeSetup.EnemyModel"/>.</summary>
    TrainedModel = 3,

    /// <summary>Goes to the hero when it sees it or remembers where it was. Only for enemies.</summary>
    Chaser = 4,
}
