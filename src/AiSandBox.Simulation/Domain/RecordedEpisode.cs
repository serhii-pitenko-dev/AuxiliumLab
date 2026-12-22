using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.Domain;

/// <summary>The initial state of an episode and all its steps, from which the state after any step follows.</summary>
internal sealed class RecordedEpisode
{
    /// <summary>By object id: the index in the list of objects.</summary>
    private readonly Dictionary<int, int> objectIndexes = [];

    /// <exception cref="RecordingUnreadableException">
    /// The initial state is not one that an episode can start from, the steps are not numbered 1, 2, 3..., or a step has an
    /// unknown object or moves one out of the grid.
    /// </exception>
    public RecordedEpisode(WorldState initialState, IReadOnlyList<EpisodeStep> steps)
    {
        try
        {
            InitialState = EpisodeSetupValidator.CopyValid(initialState, nameof(InitialState));
        }
        catch (InvalidEpisodeSetupException invalid)
        {
            throw new RecordingUnreadableException("the initial state is not valid", invalid);
        }

        Steps = steps;
        for (var index = 0; index < InitialState.Objects.Count; index++)
        {
            objectIndexes.Add(InitialState.Objects[index].Id, index);
        }

        var size = new GridSize(InitialState.Width, InitialState.Height);
        for (var index = 0; index < steps.Count; index++)
        {
            CheckStep(steps[index], expectedNumber: index + 1, size);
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

    private void CheckStep(EpisodeStep step, int expectedNumber, GridSize size)
    {
        if (step.Number != expectedNumber)
        {
            throw new RecordingUnreadableException($"step {expectedNumber} has the number {step.Number}");
        }

        CheckObject(step.ActorId.Value, expectedNumber);
        foreach (var change in step.Changes)
        {
            CheckObject(change.ObjectId, expectedNumber);
            if (!size.Contains(change.Position))
            {
                var (x, y) = change.Position;
                throw new RecordingUnreadableException(
                    $"step {expectedNumber} moves object {change.ObjectId} to ({x}, {y}), which is outside the grid");
            }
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
