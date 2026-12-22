using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.Domain;

/// <summary>The initial state of an episode and all its steps, from which the state after any step follows.</summary>
internal sealed class RecordedEpisode
{
    /// <summary>By object id: the index in the list of objects.</summary>
    private readonly Dictionary<int, int> objectIndexes = [];

    /// <exception cref="RecordingUnreadableException">
    /// The steps are not numbered 1, 2, 3..., or an object is unknown or not unique.
    /// </exception>
    public RecordedEpisode(WorldState initialState, IReadOnlyList<EpisodeStep> steps)
    {
        InitialState = initialState;
        Steps = steps;
        for (var index = 0; index < initialState.Objects.Count; index++)
        {
            var id = initialState.Objects[index].Id;
            if (!objectIndexes.TryAdd(id, index))
            {
                throw new RecordingUnreadableException($"the object id {id} is used more than once");
            }
        }

        for (var index = 0; index < steps.Count; index++)
        {
            CheckStep(steps[index], expectedNumber: index + 1);
        }
    }

    public WorldState InitialState { get; }

    public IReadOnlyList<EpisodeStep> Steps { get; }

    /// <param name="step">0 for the initial state, at most the number of steps.</param>
    public WorldState GetStateAfter(int step)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(step);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(step, Steps.Count);
        GridObjectState[] objects = [.. InitialState.Objects];
        foreach (var change in Steps.Take(step).SelectMany(item => item.Changes))
        {
            var index = objectIndexes[change.ObjectId];
            objects[index] = objects[index] with { Position = change.Position };
        }

        return InitialState with { Objects = Array.AsReadOnly(objects) };
    }

    private void CheckStep(EpisodeStep step, int expectedNumber)
    {
        if (step.Number != expectedNumber)
        {
            throw new RecordingUnreadableException($"step {expectedNumber} has the number {step.Number}");
        }

        CheckObject(step.ActorId.Value, expectedNumber);
        foreach (var change in step.Changes)
        {
            CheckObject(change.ObjectId, expectedNumber);
        }
    }

    private void CheckObject(int id, int step)
    {
        if (!objectIndexes.ContainsKey(id))
        {
            throw new RecordingUnreadableException($"step {step} has the unknown object {id}");
        }
    }
}
