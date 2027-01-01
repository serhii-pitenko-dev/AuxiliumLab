using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.Application.Trainings;

/// <summary>An actor of one episode whose actions the trainer chooses.</summary>
/// <param name="memory">What it has seen in this episode.</param>
/// <param name="input">Where its inputs are written. All actors of its side in this game use the same place.</param>
internal sealed class LearningActor(ActorId id, ActorSide side, IModelInput memory, Memory<float> input)
{
    public ActorId Id => id;

    public ActorSide Side => side;

    public ReadOnlyMemory<float> Input => input;

    /// <summary>Before the next action.</summary>
    public int StepsLeftInTurn { get; private set; }

    /// <summary>
    /// Its last action, the steps left before it, and whether its step was a hit into a wall. Everything that happens until it
    /// decides again belongs to it. Null before the first one, and when it is completed.
    /// </summary>
    public (ActorAction Action, int StepsLeftInTurn, bool HitWall)? Open { get; private set; }

    /// <summary>Of all completed decisions of the episode together. 0 when the actor has never decided.</summary>
    public double Reward { get; private set; }

    /// <summary>Called for every observation of the actor.</summary>
    public void Observe(Observation observation)
    {
        memory.Write(observation, input.Span);
        StepsLeftInTurn = observation.StepsLeftInTurn;
    }

    public void Decide(ActorAction action) => Open = (action, StepsLeftInTurn, HitWall: false);

    /// <summary>The step of the open decision was a hit into a wall.</summary>
    public void HitWall()
    {
        if (Open is { } open)
        {
            Open = open with { HitWall = true };
        }
    }

    /// <param name="reward">Of the open decision.</param>
    public void Complete(float reward)
    {
        Open = null;
        Reward += reward;
    }
}
