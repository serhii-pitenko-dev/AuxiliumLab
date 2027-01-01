using AiSandBox.Simulation.Contracts;
using static AiSandBox.Simulation.Contracts.EpisodeLimits;

namespace AiSandBox.Simulation.Domain;

/// <summary>Checks <see cref="EpisodeLimits"/> and the rules of a ready initial state.</summary>
internal static class EpisodeSetupValidator
{
    /// <summary>
    /// Returns the valid setup with its own copy of the ready state, so that the caller can go on using its objects. Runs for every
    /// episode, also of what was saved long ago. So it does not ask whether the enemies have room: see
    /// <see cref="EnemyRules.Calculate"/>.
    /// </summary>
    /// <exception cref="InvalidEpisodeSetupException">The setup is not valid.</exception>
    public static EpisodeSetup Validate(EpisodeSetup setup)
    {
        CheckLimits(nameof(EpisodeSetup.MaxTurns), setup.MaxTurns, MinTurns, MaxTurns);
        CheckLimits(nameof(EpisodeSetup.ActorSpeed), setup.ActorSpeed, MinActorSpeed, MaxActorSpeed);
        CheckLimits(nameof(EpisodeSetup.VisionRadius), setup.VisionRadius, MinVisionRadius, MaxVisionRadius);
        CheckBrain(nameof(EpisodeSetup.ActorBrain), setup.ActorBrain, ActorSide.Hero);
        CheckLimits(
            $"{nameof(EpisodeSetup.Enemies)}.{nameof(EnemySettings.Speed)}",
            setup.Enemies.Speed,
            MinActorSpeed,
            MaxActorSpeed);
        CheckLimits(
            $"{nameof(EpisodeSetup.Enemies)}.{nameof(EnemySettings.VisionRadius)}",
            setup.Enemies.VisionRadius,
            MinVisionRadius,
            MaxVisionRadius);
        CheckBrain($"{nameof(EpisodeSetup.Enemies)}.{nameof(EnemySettings.Brain)}", setup.Enemies.Brain, ActorSide.Enemy);

        switch (setup)
        {
            case { Map: { } map, InitialState: null }:
                CheckMap(map);
                CheckEnemyCount(map);
                EnemyRules.CheckSteps(setup.MaxTurns, setup.ActorSpeed, map.EnemyCount, setup.Enemies.Speed);
                return setup;
            case { Map: null, InitialState: { } initialState }:
                var state = CopyValid(initialState, nameof(EpisodeSetup.InitialState));
                EnemyRules.CheckSteps(setup.MaxTurns, setup.ActorSpeed, state.CountEnemies(), setup.Enemies.Speed);
                return setup with { InitialState = state };
            default:
                throw new InvalidEpisodeSetupException(
                    nameof(EpisodeSetup.Map),
                    $"Exactly one of Map and InitialState must be given, but {(setup.Map is null ? "none is" : "both are")}.");
        }
    }

    /// <summary>
    /// Not a part of <see cref="Validate"/>: that also checks settings to be saved, and a model is loaded only to be played with.
    /// </summary>
    /// <exception cref="InvalidEpisodeSetupException">A model is missing, or does not fit to the other settings.</exception>
    public static void CheckModel(EpisodeSetup setup)
    {
        CheckModel(
            nameof(EpisodeSetup.Model),
            setup.Model,
            setup.ActorBrain,
            nameof(EpisodeSetup.VisionRadius),
            setup.VisionRadius);
        CheckModel(
            nameof(EpisodeSetup.EnemyModel),
            setup.EnemyModel,
            setup.Enemies.Brain,
            $"{nameof(EpisodeSetup.Enemies)}.{nameof(EnemySettings.VisionRadius)}",
            setup.Enemies.VisionRadius);
    }

    private static void CheckModel(
        string setting, ITrainedModel? model, BrainKind brain, string radiusSetting, int radius)
    {
        if ((brain == BrainKind.TrainedModel) != (model is not null))
        {
            throw new InvalidEpisodeSetupException(
                setting, $"{setting} must be given exactly with the brain {BrainKind.TrainedModel}, but the brain is {brain}.");
        }

        if (model is not null && model.VisionRadius != radius)
        {
            throw new InvalidEpisodeSetupException(
                radiusSetting, $"{radiusSetting} is {radius}, but the model was trained with {model.VisionRadius}.");
        }
    }

    /// <summary>Everything except the number of the enemies.</summary>
    /// <exception cref="InvalidEpisodeSetupException">A setting is outside its limits.</exception>
    public static void CheckMap(MapSettings map)
    {
        CheckLimits(nameof(MapSettings.Width), map.Width, MinWidth, MaxWidth);
        CheckLimits(nameof(MapSettings.Height), map.Height, MinHeight, MaxHeight);
        CheckLimits(
            nameof(MapSettings.BlockSharePercent), map.BlockSharePercent, MinBlockSharePercent, MaxBlockSharePercent);
        CheckLimits(nameof(MapSettings.EnemyDistance), map.EnemyDistance, MinEnemyDistance, MaxEnemyDistance);
    }

    /// <exception cref="InvalidEpisodeSetupException">The number is outside its limits, whatever the map is.</exception>
    public static void CheckEnemyCount(MapSettings map) =>
        CheckLimits(nameof(MapSettings.EnemyCount), map.EnemyCount, MinEnemies, MaxEnemies);

    /// <exception cref="InvalidEpisodeSetupException">The brain cannot play the side.</exception>
    public static void CheckBrain(string setting, BrainKind brain, ActorSide side)
    {
        if (!SideBrains.Get(side).Contains(brain))
        {
            throw new InvalidEpisodeSetupException(
                setting,
                $"{setting} is {brain}, but must be one of: {string.Join(", ", SideBrains.Get(side))}.");
        }
    }

    public static void CheckLimits(string setting, int value, int min, int max)
    {
        if (value < min || value > max)
        {
            throw new InvalidEpisodeSetupException(setting, $"{setting} is {value}, but must be from {min} to {max}.");
        }
    }

    /// <summary>Returns a copy of the ready state.</summary>
    /// <param name="setting">Where the state comes from: <see cref="InvalidEpisodeSetupException.Setting"/>.</param>
    /// <exception cref="InvalidEpisodeSetupException">The state is not valid.</exception>
    public static WorldState CopyValid(WorldState state, string setting)
    {
        if (state.Width is < MinWidth or > MaxWidth || state.Height is < MinHeight or > MaxHeight)
        {
            throw InvalidState(
                setting,
                $"the size is {state.Width}x{state.Height}, but must be from {MinWidth}x{MinHeight} to {MaxWidth}x{MaxHeight}");
        }

        if (state.Objects is null)
        {
            throw InvalidState(setting, "it has no list of objects");
        }

        // Copied before the checks: what was checked is what the episode uses.
        GridObjectState[] objects = [.. state.Objects];
        var size = new GridSize(state.Width, state.Height);
        var closed = CheckObjects(objects, size, setting);
        var actor = Single(objects, GridObjectKind.Actor, setting);
        var exit = Single(objects, GridObjectKind.Exit, setting);
        if (actor.Position == exit.Position)
        {
            throw InvalidState(setting, "the actor is already on the exit");
        }

        var enemies = Array.FindAll(objects, item => item.Kind == GridObjectKind.Enemy);
        if (enemies.Length > MaxEnemies)
        {
            throw InvalidState(setting, $"it has {enemies.Length} enemies, but can have at most {MaxEnemies}");
        }

        if (Array.Exists(enemies, enemy => enemy.Position == exit.Position))
        {
            throw InvalidState(setting, "an enemy is on the exit");
        }

        if (PathSearch.FindPath(size, closed, actor.Position, exit.Position, Movement.All) is null)
        {
            throw InvalidState(setting, "there is no path from the actor to the exit");
        }

        return new WorldState(state.Width, state.Height, Array.AsReadOnly(objects));
    }

    /// <summary>Checks each object and returns for each cell whether it is closed for the hero: enemies close no way.</summary>
    private static bool[] CheckObjects(GridObjectState[] objects, GridSize size, string setting)
    {
        var ids = new HashSet<int>();
        var closed = new bool[size.CellCount];
        var taken = new bool[size.CellCount];
        foreach (var item in objects)
        {
            if (!Enum.IsDefined(item.Kind))
            {
                throw InvalidState(setting, $"object {item.Id} has the unknown kind {item.Kind}");
            }

            if (item.Id < 1)
            {
                throw InvalidState(setting, $"the id {item.Id} is below 1");
            }

            if (!ids.Add(item.Id))
            {
                throw InvalidState(setting, $"the id {item.Id} is used more than once");
            }

            var (x, y) = item.Position;
            if (!size.Contains(item.Position))
            {
                throw InvalidState(setting, $"object {item.Id} at ({x}, {y}) is outside the grid");
            }

            if (!GridObject.Create(item).Passable)
            {
                var cell = size.IndexOf(item.Position);
                if (taken[cell])
                {
                    throw InvalidState(setting, $"cell ({x}, {y}) has two objects that are not passable");
                }

                taken[cell] = true;
                closed[cell] = item.Kind != GridObjectKind.Enemy;
            }
        }

        return closed;
    }

    private static GridObjectState Single(GridObjectState[] objects, GridObjectKind kind, string setting)
    {
        var found = Array.FindAll(objects, item => item.Kind == kind);
        return found is [var single]
            ? single
            : throw InvalidState(setting, $"it has {found.Length} objects of the kind {kind}, but must have exactly one");
    }

    private static InvalidEpisodeSetupException InvalidState(string setting, string problem) =>
        new(setting, $"{setting} is not valid: {problem}.");
}
