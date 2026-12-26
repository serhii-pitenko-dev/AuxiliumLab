namespace AiSandBox.Simulation.Contracts;

/// <summary>Who learns in a training. The numbers are saved in the database.</summary>
public enum LearningMode
{
    /// <summary>The hero. Host plays the enemies, when there are some.</summary>
    Hero = 1,

    /// <summary>The enemies, all with one model. Host plays the hero.</summary>
    Enemies = 2,

    /// <summary>Both sides, one at a time. The other one plays its latest model.</summary>
    BothInTurns = 3,

    /// <summary>Both sides in the same games.</summary>
    BothAtOnce = 4,
}
