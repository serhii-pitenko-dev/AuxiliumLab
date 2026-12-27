namespace AiSandBox.Simulation.Domain;

/// <summary>What came of a move of an actor, and who has stopped it.</summary>
internal enum MoveResult
{
    Moved,

    /// <summary>By a block or the edge.</summary>
    BlockedByWall,

    /// <summary>Only an enemy can be stopped by it.</summary>
    BlockedByExit,

    /// <summary>One enemy by another one.</summary>
    BlockedByEnemy,
}
