namespace AiSandBox.Simulation.Contracts;

/// <summary>
/// The probabilities from which a trained model has drawn the action of one step, in the order of <see cref="ActorAction"/>, each
/// rounded to a whole percent from 0 to 100. Their sum can differ a little from 100. Nine bytes in the step that has them, no list.
/// </summary>
public readonly record struct MoveProbabilities(
    byte Up,
    byte Down,
    byte Left,
    byte Right,
    byte Stay,
    byte UpLeft,
    byte UpRight,
    byte DownLeft,
    byte DownRight)
{
    /// <summary>In the order of <see cref="ActorAction"/>.</summary>
    public int[] ToArray() => [Up, Down, Left, Right, Stay, UpLeft, UpRight, DownLeft, DownRight];
}
