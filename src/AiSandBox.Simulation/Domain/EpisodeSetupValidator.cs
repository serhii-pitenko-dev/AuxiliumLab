using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.Domain;

/// <summary>The limits of the settings of an episode and the rules of a ready initial state.</summary>
internal static class EpisodeSetupValidator
{
    private const int MinWidth = 2;
    private const int MaxWidth = 100;
    private const int MinHeight = 1;
    private const int MaxHeight = 100;
    private const int MinBlockSharePercent = 0;
    private const int MaxBlockSharePercent = 50;
    private const int MinTurns = 1;
    private const int MaxTurns = 10_000;
    private const int MinActorSpeed = 1;
    private const int MaxActorSpeed = 10;

    /// <summary>
    /// Returns the valid setup with its own copy of the ready state, so that the caller can go on using its objects.
    /// </summary>
    /// <exception cref="InvalidEpisodeSetupException">The setup is not valid.</exception>
    public static EpisodeSetup Validate(EpisodeSetup setup)
    {
        CheckLimits(nameof(EpisodeSetup.MaxTurns), setup.MaxTurns, MinTurns, MaxTurns);
        CheckLimits(nameof(EpisodeSetup.ActorSpeed), setup.ActorSpeed, MinActorSpeed, MaxActorSpeed);
        if (!Enum.IsDefined(setup.ActorBrain))
        {
            throw new InvalidEpisodeSetupException(
                nameof(EpisodeSetup.ActorBrain),
                $"ActorBrain is {setup.ActorBrain}, which is not a known brain.");
        }

        switch (setup)
        {
            case { Map: { } map, InitialState: null }:
                CheckLimits(nameof(MapSettings.Width), map.Width, MinWidth, MaxWidth);
                CheckLimits(nameof(MapSettings.Height), map.Height, MinHeight, MaxHeight);
                CheckLimits(
                    nameof(MapSettings.BlockSharePercent),
                    map.BlockSharePercent,
                    MinBlockSharePercent,
                    MaxBlockSharePercent);
                return setup;
            case { Map: null, InitialState: { } initialState }:
                return setup with { InitialState = CopyValid(initialState) };
            default:
                throw new InvalidEpisodeSetupException(
                    nameof(EpisodeSetup.Map),
                    $"Exactly one of Map and InitialState must be given, but {(setup.Map is null ? "none is" : "both are")}.");
        }
    }

    private static void CheckLimits(string setting, int value, int min, int max)
    {
        if (value < min || value > max)
        {
            throw new InvalidEpisodeSetupException(setting, $"{setting} is {value}, but must be from {min} to {max}.");
        }
    }

    private static WorldState CopyValid(WorldState state)
    {
        if (state.Width is < MinWidth or > MaxWidth || state.Height is < MinHeight or > MaxHeight)
        {
            throw InvalidState(
                $"the size is {state.Width}x{state.Height}, but must be from {MinWidth}x{MinHeight} to {MaxWidth}x{MaxHeight}");
        }

        if (state.Objects is null)
        {
            throw InvalidState("it has no list of objects");
        }

        // Copied before the checks: what was checked is what the episode uses.
        GridObjectState[] objects = [.. state.Objects];
        var size = new GridSize(state.Width, state.Height);
        var closed = CheckObjects(objects, size);
        var actor = Single(objects, GridObjectKind.Actor);
        var exit = Single(objects, GridObjectKind.Exit);
        if (actor.Position == exit.Position)
        {
            throw InvalidState("the actor is already on the exit");
        }

        if (PathSearch.FindPath(size, closed, actor.Position, exit.Position) is null)
        {
            throw InvalidState("there is no path from the actor to the exit");
        }

        return new WorldState(state.Width, state.Height, Array.AsReadOnly(objects));
    }

    /// <summary>Checks each object and returns for each cell whether it has an object that is not passable.</summary>
    private static bool[] CheckObjects(GridObjectState[] objects, GridSize size)
    {
        var ids = new HashSet<int>();
        var closed = new bool[size.CellCount];
        foreach (var item in objects)
        {
            if (!Enum.IsDefined(item.Kind))
            {
                throw InvalidState($"object {item.Id} has the unknown kind {item.Kind}");
            }

            if (item.Id < 1)
            {
                throw InvalidState($"the id {item.Id} is below 1");
            }

            if (!ids.Add(item.Id))
            {
                throw InvalidState($"the id {item.Id} is used more than once");
            }

            var (x, y) = item.Position;
            if (!size.Contains(item.Position))
            {
                throw InvalidState($"object {item.Id} at ({x}, {y}) is outside the grid");
            }

            if (!GridObject.Create(item).Passable)
            {
                var cell = size.IndexOf(item.Position);
                if (closed[cell])
                {
                    throw InvalidState($"cell ({x}, {y}) has two objects that are not passable");
                }

                closed[cell] = true;
            }
        }

        return closed;
    }

    private static GridObjectState Single(GridObjectState[] objects, GridObjectKind kind)
    {
        var found = Array.FindAll(objects, item => item.Kind == kind);
        return found is [var single]
            ? single
            : throw InvalidState($"it has {found.Length} objects of the kind {kind}, but must have exactly one");
    }

    private static InvalidEpisodeSetupException InvalidState(string problem) =>
        new(nameof(EpisodeSetup.InitialState), $"InitialState is not valid: {problem}.");
}
