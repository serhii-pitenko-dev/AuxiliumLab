using AiSandBox.Api.Dtos;
using AiSandBox.SharedKernel;
using AiSandBox.UI.Web.Api;
using AiSandBox.UI.Web.Features.EpisodeForms;
using AiSandBox.UI.Web.Shell;

namespace AiSandBox.UI.Web.Features.Training.Start;

/// <summary>
/// One training as it would be with these values: what has a meaning in it, what follows from it for its stages, and what is wrong
/// with it as far as the form can know. It changes nothing and knows no answer of Host to a start: both belong to
/// <see cref="TrainingForm"/>.
/// </summary>
/// <param name="options">The limits and defaults.</param>
/// <param name="mode">Who learns.</param>
/// <param name="enemyWay">What the value of the enemies means.</param>
/// <param name="values">All other settings.</param>
/// <param name="stages">The rows of the form. They are the same for every set of values.</param>
/// <param name="mustHaveEnemies">
/// The value of the enemies varies: there are enemies in every variant, and a value that gives none is only an error.
/// </param>
internal sealed class TrainingConditions(
    OptionsDto options,
    TrainingModeDto mode,
    EnemyWay enemyWay,
    TrainingValues values,
    IReadOnlyList<TrainingStageFields> stages,
    bool mustHaveEnemies = false)
{
    private readonly TrainingOptionsDto limits = options.Training;

    public TrainingValues Values => values;

    public TrainingOptionsDto Options => limits;

    public EnemyOptionsDto EnemyOptions => options.Enemies;

    public bool HeroLearns => mode.Sides.Contains(ActorSides.Hero);

    public bool EnemiesLearn => mode.Sides.Contains(ActorSides.Enemy);

    /// <summary>The other settings of the enemies have a meaning.</summary>
    public bool HasEnemies => mustHaveEnemies || values.EnemyValue > 0;

    /// <summary>This training is not possible without them.</summary>
    public bool NeedsEnemies => mustHaveEnemies || mode.WithoutEnemies is null;

    /// <summary>The stages have the mark <em>With enemies</em>. Otherwise all have the enemies, or there are none.</summary>
    public bool HasMarks => HasEnemies && mode.CanHaveStagesWithoutEnemies;

    /// <summary>What has a meaning in this training: a setting whose default is null has none.</summary>
    public TrainingDefaultsDto Meaning => HasEnemies ? mode.WithEnemies : mode.WithoutEnemies ?? mode.WithEnemies;

    /// <summary>The default follows the settings until the user gives a threshold.</summary>
    public int? ThresholdPercent => values.HasOwnThreshold ? values.OwnThresholdPercent : Meaning.ThresholdPercent;

    /// <summary>A trained model plays only with the vision radius that it was trained with.</summary>
    public bool IsVisionRadiusFixed => !HeroLearns && values.Brain.ModelId is not null;

    /// <inheritdoc cref="IsVisionRadiusFixed"/>
    public bool IsEnemyVisionRadiusFixed => !EnemiesLearn && values.EnemyBrain.ModelId is not null;

    /// <summary>That of the model while <see cref="IsVisionRadiusFixed"/>.</summary>
    public int? VisionRadius => IsVisionRadiusFixed ? values.ModelVisionRadius : values.OwnVisionRadius;

    /// <summary>That of the model while <see cref="IsEnemyVisionRadiusFixed"/>.</summary>
    public int? EnemyVisionRadius => IsEnemyVisionRadiusFixed ? values.ModelEnemyVisionRadius : values.OwnEnemyVisionRadius;

    /// <summary>1 to 10 when the hero learns.</summary>
    public LimitsDto VisionRadiusLimits => HeroLearns ? limits.VisionRadius : options.VisionRadius;

    public LimitsDto EnemyVisionRadiusLimits => EnemiesLearn ? limits.VisionRadius : options.Enemies.VisionRadius;

    /// <summary>
    /// The sum of the rewards of the hero in an episode that finds the exit after half of its steps, without hits into a wall. Null
    /// while a field it depends on is empty or not valid, as are all values below.
    /// </summary>
    public decimal? HalfwayReward =>
        GetError(VaryingSettings.ExitReward, values.ExitReward) is null
            && GetError(VaryingSettings.Penalty, values.Penalty) is null
            ? values.ExitReward + (values.Penalty / 2)
            : null;

    /// <summary>The same of an enemy when the hero is caught after half of the steps, without the bonus.</summary>
    public decimal? HalfwayCatchReward =>
        GetError(VaryingSettings.EnemyCatchReward, values.CatchReward) is null
            && GetError(VaryingSettings.EnemyPenalty, values.EnemyPenalty) is null
            ? values.CatchReward + (values.EnemyPenalty / 2)
            : null;

    /// <summary>The maps of the stage have the enemies of the training.</summary>
    public bool IsWithEnemies(TrainingStageFields stage) => HasEnemies && (stage.IsMarked || !HasMarks);

    /// <summary>The number that counts: the typed one, otherwise the calculated one.</summary>
    public int? GetEnemyCount(TrainingStageFields stage) => values.EnemyValue is null || (mustHaveEnemies && values.EnemyValue <= 0) ? null
        : !IsWithEnemies(stage) ? 0
        : stage.TypedEnemyCount is null
            ? GetEnemyCount(stage.Cells is null ? null : stage.Width, stage.Cells is null ? null : stage.Height)
        : GetErrorOfTypedCount(stage.TypedEnemyCount) is null ? (int)stage.TypedEnemyCount
        : null;

    /// <summary>For the enemies on the maps of the stage. Null while its size is not valid.</summary>
    public EnemyRoom? GetEnemyRoom(TrainingStageFields stage) =>
        stage.Cells is null ? null : GetEnemyRoom(stage.Width!.Value, stage.Height!.Value);

    /// <summary>In steps of an actor of a side that learns.</summary>
    public int? GetLongestEpisode(TrainingStageFields stage, string side) =>
        TrainingStageFields.IsWithin(limits.MaxTurns, stage.MaxTurns) && GetSpeed(side) is { } speed
            && stage.MaxTurns * speed is { } steps && steps <= limits.MaxEpisodeSteps
            ? steps
            : null;

    /// <summary>The penalty of a side for the steps of a whole episode, for one of them.</summary>
    public decimal? GetPenaltyPerStep(TrainingStageFields stage, string side)
    {
        var (setting, penalty) = side == ActorSides.Hero
            ? (VaryingSettings.Penalty, values.Penalty)
            : (VaryingSettings.EnemyPenalty, values.EnemyPenalty);
        return GetError(setting, penalty) is null ? penalty / GetLongestEpisode(stage, side) : null;
    }

    /// <summary>Null also with enemies: there a rollout is not measured in steps.</summary>
    public int? GetStepsPerGame(TrainingStageFields stage) =>
        !HasEnemies && GetLongestEpisode(stage, ActorSides.Hero) is { } steps
            ? Math.Max(limits.Rollout.EpisodesPerGame * steps, limits.Rollout.MinStepsPerGame)
            : null;

    public int? GetGames(TrainingStageFields stage) => HasEnemies
        ? limits.Rollout.GamesWithEnemies
        : GetStepsPerGame(stage) is { } steps
            ? Math.Clamp(limits.Rollout.Steps / steps, limits.Rollout.MinGames, limits.Rollout.MaxGames)
            : null;

    /// <summary>
    /// The most that an actor of a side can lose by hits into a wall in one episode: every step of the longest episode of all stages
    /// is a hit.
    /// </summary>
    public (decimal Price, int Turns, int Speed)? GetHighestWallCost(string side)
    {
        var (setting, price) = side == ActorSides.Hero
            ? (VaryingSettings.WallPenalty, values.WallPenalty)
            : (VaryingSettings.EnemyWallPenalty, values.EnemyWallPenalty);
        return GetError(setting, price) is null && price is { } value
            && GetSpeed(side) is { } speed
            && stages.All(stage => GetLongestEpisode(stage, side) is not null)
            && stages.Max(stage => stage.MaxTurns) is { } turns
            ? (value, turns, speed)
            : null;
    }

    /// <summary>Of the value and of the numbers that it gives in the stages that have no typed one.</summary>
    public string? GetEnemyValueError(decimal? value)
    {
        if (EnemyAmounts.GetError(options.Enemies, enemyWay, value, NeedsEnemies) is { } error)
        {
            return error;
        }

        if (IsDistanceTooLarge)
        {
            return null;
        }

        var amount = new EnemyAmount(enemyWay, value!.Value);
        // What is possible in the stage with the smallest possible value is possible in every stage.
        var (index, room) = stages.Index()
            .Where(row => IsWithEnemies(row.Item) && row.Item.TypedEnemyCount is null)
            .Select(row => (row.Index, Room: GetEnemyRoom(row.Item)))
            .Where(row => row.Room is not null)
            .OrderBy(row => row.Room!.GetLargestValue(amount))
            .FirstOrDefault();
        return room?.GetError(amount, $"in stage {index + 1}");
    }

    /// <summary>
    /// For a value within its limits. Every stage with enemies has to be wider. It is the first error of the enemies: as long as it is
    /// there, nothing is said about their number.
    /// </summary>
    public string? GetEnemyDistanceError(int? distance)
    {
        var (index, stage) = stages.Index()
            .Where(row => IsWithEnemies(row.Item) && TrainingStageFields.IsWithin(limits.Width, row.Item.Width))
            .OrderBy(row => row.Item.Width)
            .FirstOrDefault();
        return stage is not null && distance >= stage.Width
            ? $"Is {distance}, but must be smaller than the width of every stage with enemies, and stage {index + 1} has {stage.Width}: "
                + "set a smaller distance, a wider stage, or a stage without enemies."
            : null;
    }

    /// <summary>Of a typed number. The calculated one is a question of the value.</summary>
    public string? GetEnemyCountError(TrainingStageFields stage, decimal? typed) => GetErrorOfTypedCount(typed)
        ?? (IsDistanceTooLarge ? null : GetEnemyRoom(stage)?.GetErrorOfTyped((int)typed!.Value));

    /// <summary>For a value within its limits.</summary>
    public string? GetTurnsError(TrainingStageFields stage, int? turns)
    {
        if (turns * mode.Sides.Max(GetSpeed) > limits.MaxEpisodeSteps)
        {
            return $"Turns x speed must be at most {Format.Count(limits.MaxEpisodeSteps)}.";
        }

        // Too many enemies are an error of their own, and so is a distance that leaves no room for them.
        var count = GetEnemyCount(stage);
        var enemies = IsDistanceTooLarge || count > (GetEnemyRoom(stage)?.Limit ?? EnemyAmount.MaxCount) ? null : (long?)count;
        var stepsPerTurn = values.ActorSpeed + (IsWithEnemies(stage) ? enemies * values.EnemySpeed : 0);
        return turns * stepsPerTurn > options.MaxEpisodeSteps
            ? EpisodeForm.GetErrorOfAllSteps(options.MaxEpisodeSteps, stepsPerTurn!.Value)
            : null;
    }

    /// <summary>What is wrong with the marks of all stages together. Null: nothing.</summary>
    public string? GetMarksError() => HasMarks && !stages.Any(IsWithEnemies) ? "At least one stage must have enemies." : null;

    /// <summary>What is wrong with a reward or penalty.</summary>
    /// <param name="setting">One of <see cref="VaryingSettings"/>.</param>
    /// <param name="value">As it stands in its field.</param>
    public string? GetError(string setting, decimal? value) => GetRewardLimits(setting).GetError(value);

    /// <summary>Of a setting with whole numbers, in a training where these sides learn.</summary>
    public LimitsDto GetLimits(string setting) => VaryingField.Of(setting).Limits!(this);

    public RewardLimits GetRewardLimits(string setting) => VaryingField.Of(setting).RewardLimits!(limits);

    /// <summary>For the stages of a map of this size, with all settings that count for them.</summary>
    public ProposedStagesQueryDto GetQuery(int? width, int? height)
    {
        var amount = EnemyAmounts.ToDto(enemyWay, values.EnemyValue);
        return new ProposedStagesQueryDto
        {
            Width = width,
            Height = height,
            ActorSpeed = values.ActorSpeed,
            Learns = mode.Learns,
            EnemyWay = amount.Way,
            EnemyCount = amount.Count,
            EnemyValue = amount.Value,
            EnemySpeed = values.EnemySpeed,
            EnemyDistance = values.EnemyDistance,
            BlockSharePercent = values.BlockSharePercent,
        };
    }

    /// <summary>
    /// All values of <see cref="GetQuery"/> are within their own limits. What they have to do with each other is a question for Host,
    /// which says what is wrong.
    /// </summary>
    public bool IsQueryValid(int? width, int? height) =>
        LimitTexts.GetErrorOfRequired(limits.ProposalWidth, width) is null
        && LimitTexts.GetErrorOfRequired(limits.ProposalHeight, height) is null
        && LimitTexts.GetErrorOfRequired(limits.ActorSpeed, values.ActorSpeed) is null
        && EnemyAmounts.GetError(options.Enemies, enemyWay, values.EnemyValue, NeedsEnemies) is null
        && (!HasEnemies
            || (LimitTexts.GetErrorOfRequired(options.Enemies.Speed, values.EnemySpeed) is null
                && LimitTexts.GetErrorOfRequired(options.Enemies.Distance, values.EnemyDistance) is null
                && LimitTexts.GetErrorOfRequired(limits.BlockSharePercent, values.BlockSharePercent) is null));

    /// <summary>A map of this size, which is within its limits, has more enemies than room for them.</summary>
    public bool HasTooManyEnemies(int width, int height) =>
        GetEnemyCount(width, height) > GetEnemyRoom(width, height).Limit;

    /// <summary>The distance is valid, but not in the narrowest stage with enemies.</summary>
    private bool IsDistanceTooLarge => GetEnemyDistanceError(values.EnemyDistance) is not null;

    /// <summary>Steps in a turn of an actor of this side.</summary>
    private int? GetSpeed(string side)
    {
        var speed = side == ActorSides.Hero ? values.ActorSpeed : values.EnemySpeed;
        return TrainingStageFields.IsWithin(limits.ActorSpeed, speed) ? speed : null;
    }

    /// <summary>On a map of this size, see <see cref="EnemyAmounts.GetCount"/>.</summary>
    private int? GetEnemyCount(int? width, int? height) =>
        EnemyAmounts.GetCount(options.Enemies, enemyWay, values.EnemyValue, width, height);

    /// <summary>On a map of this size, which is within its limits.</summary>
    private EnemyRoom GetEnemyRoom(int width, int height) => new(
        width, height, options.Enemies.Distance, values.EnemyDistance, limits.BlockSharePercent, values.BlockSharePercent);

    /// <summary>What is wrong with a typed number on every map.</summary>
    private string? GetErrorOfTypedCount(decimal? typed) =>
        EnemyAmounts.GetError(options.Enemies, EnemyWay.FixedNumber, typed, needsEnemies: true);
}
