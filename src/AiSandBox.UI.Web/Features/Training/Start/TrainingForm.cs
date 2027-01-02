using AiSandBox.Api.Dtos;
using AiSandBox.SharedKernel;
using AiSandBox.UI.Web.Api;
using AiSandBox.UI.Web.Features.EpisodeForms;
using AiSandBox.UI.Web.Shell;

namespace AiSandBox.UI.Web.Features.Training.Start;

/// <summary>
/// A new training as its form has it, and its start: what the user does, the proposals and what Host has refused. It begins with the
/// defaults of Host. What follows from the values is in <see cref="TrainingConditions"/>.
/// </summary>
public sealed class TrainingForm
{
    /// <summary>The number grows with the maps of the stages, but not as fast as their area.</summary>
    private const EnemyWay FirstEnemyWay = EnemyWay.Per10x10BySide;

    private readonly CommandSender commands;

    private readonly OptionsDto allOptions;

    private readonly List<TrainingStageFields> stages = [];

    /// <summary>The common ones. What varies has its own in <see cref="Variants"/>, and here the value from before.</summary>
    private TrainingValues values;

    /// <summary>
    /// The name that is sent: typed, or kept with <see cref="KeepsName"/>, also when it equals <see cref="NameOfHost"/>. Null: Host
    /// makes the name.
    /// </summary>
    private string? ownName;

    /// <summary>The value of <see cref="EpisodesPerStage"/> that the stages have got last.</summary>
    private int? appliedEpisodes;

    /// <summary>The stages have got a number of the user. It stays true, also when the first number comes back.</summary>
    private bool hasEpisodesOfUser;

    /// <summary>What the last proposal has given, and what the last one was asked for, also when it has failed.</summary>
    private IReadOnlyList<ProposedStageDto> proposed = [];

    private ProposedStagesQueryDto asked;

    /// <summary>Raised by every change of a setting or a row, also by one that is taken back.</summary>
    private int version;

    /// <summary>The proposal that is read was not asked for by the user, see <see cref="FollowSettingsAsync"/>.</summary>
    private bool isFollowing;

    /// <summary>What was sent last.</summary>
    private SentStart? sent;

    /// <param name="options">The limits and defaults.</param>
    /// <param name="proposed">The stages for <see cref="GetFirstQuery"/>.</param>
    /// <param name="commands">Sends the start.</param>
    internal TrainingForm(OptionsDto options, IReadOnlyList<ProposedStageDto> proposed, CommandSender commands)
    {
        this.commands = commands;
        allOptions = options;
        Options = options.Training;
        HeroBrains = new SideBrains(ActorSides.Hero, options.Brains);
        EnemyBrains = new SideBrains(ActorSides.Enemy, options.Enemies.Brains);
        Mode = Options.Modes[0];
        values = TrainingValues.GetDefaults(options);
        Variants = new VariantTable(Options.Variants);
        EpisodesPerStage = appliedEpisodes = Mode.Episodes;
        ProposalWidth = Options.ProposalWidth.Default;
        ProposalHeight = Options.ProposalHeight.Default;
        asked = Trainings[0].GetQuery(ProposalWidth, ProposalHeight);
        SetStages(proposed);
    }

    internal TrainingOptionsDto Options { get; }

    internal EnemyOptionsDto EnemyOptions => allOptions.Enemies;

    internal SideBrains HeroBrains { get; }

    internal SideBrains EnemyBrains { get; }

    /// <summary>
    /// The training with the common values, which decide what the form shows. While the value of the enemies varies, there are some,
    /// whatever the common one is.
    /// </summary>
    internal TrainingConditions Conditions => new(
        allOptions, Mode, EnemyWay, WithoutVaryingModels(), stages, Varies(VaryingSettings.EnemyValue));

    /// <summary>Everything that would be started now: the one training, or one for every variant.</summary>
    internal IReadOnlyList<TrainingConditions> Trainings =>
        Variants.IsOn ? [.. Enumerable.Range(0, Variants.Count).Select(GetVariant)] : [Conditions];

    internal VariantTable Variants { get; }

    /// <summary>The setting has a row, so its common value does not count.</summary>
    internal bool Varies(string setting) => Variants.Varies(setting);

    /// <summary>The settings that <em>Add setting</em> offers.</summary>
    internal IEnumerable<string> AvailableSettings => GetPossible(Meaning).Where(setting => Variants.Find(setting) is null);

    /// <summary>The side plays with a model in every variant, so its common radius has no meaning.</summary>
    /// <param name="side">One of <see cref="ActorSides"/>.</param>
    internal bool PlaysOnlyWithModels(string side) =>
        Variants.IsOn
        && Variants.Rows.FirstOrDefault(row => row.Field.IsBrain && row.Field.Side == side) is { } brains
        && brains.Cells.TrueForAll(cell => cell.Brain!.ModelId is not null);

    /// <summary>A name of an experiment is shorter: its trainings have it with the number of their variant.</summary>
    internal int MaxNameLength => Variants.IsOn ? Options.MaxExperimentNameLength : Options.MaxNameLength;

    /// <summary>
    /// Follows the settings as <see cref="NameOfHost"/>. A name that is set here stays until it is emptied or the user changes a
    /// setting, see <see cref="FollowWithName"/>. With <see cref="KeepsName"/> nothing else changes it, and an empty one is an error.
    /// </summary>
    internal string? Name
    {
        get => ownName ?? NameOfHost;
        set => ownName = !string.IsNullOrEmpty(value) ? value : KeepsName ? "" : null;
    }

    /// <summary>The user has typed in the field of the name, perhaps the text that stands there already.</summary>
    internal void KeepTypedName() => ownName ??= NameOfHost;

    /// <summary>Host makes the name, and adds the number of the training to it.</summary>
    internal bool HasNameOfHost => ownName is null;

    /// <summary>No setting changes the name. Off: it is that of Host again.</summary>
    internal bool KeepsName
    {
        get;
        set
        {
            if (field != value)
            {
                field = value;
                ownName = value ? Name : null;
            }
        }
    }

    /// <summary>Who learns, see <see cref="SetMode"/>.</summary>
    internal TrainingModeDto Mode { get; private set; }

    internal bool HeroLearns => Conditions.HeroLearns;

    internal bool EnemiesLearn => Conditions.EnemiesLearn;

    /// <summary>Only when the sides learn in turns.</summary>
    internal int? LearningsPerPhase
    {
        get => values.LearningsPerPhase;
        set => Set(values with { LearningsPerPhase = value });
    }

    internal int? BlockSharePercent
    {
        get => values.BlockSharePercent;
        set => Set(values with { BlockSharePercent = value });
    }

    /// <summary>Of the hero, as are the radius and the brain below.</summary>
    internal int? ActorSpeed
    {
        get => values.ActorSpeed;
        set => Set(values with { ActorSpeed = value });
    }

    /// <summary>That of the model while <see cref="IsVisionRadiusFixed"/>.</summary>
    internal int? VisionRadius
    {
        get => Conditions.VisionRadius;
        set => Set(values with { OwnVisionRadius = value });
    }

    /// <summary>Only when the hero does not learn, see <see cref="Choose"/>.</summary>
    internal BrainChoice Brain => values.Brain;

    /// <summary>What <see cref="EnemyValue"/> means, see <see cref="SetEnemyWay"/>.</summary>
    internal EnemyWay EnemyWay { get; private set; } = FirstEnemyWay;

    /// <summary>The number of enemies of every stage follows from it, see <see cref="SetEnemyValue"/>.</summary>
    internal decimal? EnemyValue => values.EnemyValue;

    /// <summary>The other settings of the enemies have a meaning, and their fields are shown.</summary>
    internal bool HasEnemies => Conditions.HasEnemies;

    /// <summary>This mode is not possible without them.</summary>
    internal bool NeedsEnemies => Conditions.NeedsEnemies;

    /// <summary>The smallest one to the hero at the start.</summary>
    internal int? EnemyDistance
    {
        get => values.EnemyDistance;
        set => Set(values with { EnemyDistance = value });
    }

    internal int? EnemySpeed
    {
        get => values.EnemySpeed;
        set => Set(values with { EnemySpeed = value });
    }

    /// <summary>That of the model while <see cref="IsEnemyVisionRadiusFixed"/>.</summary>
    internal int? EnemyVisionRadius
    {
        get => Conditions.EnemyVisionRadius;
        set => Set(values with { OwnEnemyVisionRadius = value });
    }

    /// <summary>Only when the enemies do not learn, see <see cref="ChooseForEnemies"/>.</summary>
    internal BrainChoice EnemyBrain => values.EnemyBrain;

    /// <summary>A trained model plays only with the vision radius that it was trained with.</summary>
    internal bool IsVisionRadiusFixed => Conditions.IsVisionRadiusFixed;

    /// <inheritdoc cref="IsVisionRadiusFixed"/>
    internal bool IsEnemyVisionRadiusFixed => Conditions.IsEnemyVisionRadiusFixed;

    /// <summary>1 to 10 when the hero learns.</summary>
    internal LimitsDto VisionRadiusLimits => Conditions.VisionRadiusLimits;

    internal LimitsDto EnemyVisionRadiusLimits => Conditions.EnemyVisionRadiusLimits;

    /// <summary>For the hero, as the three below.</summary>
    internal decimal? ExitReward
    {
        get => values.ExitReward;
        set => Set(values with { ExitReward = value });
    }

    internal decimal? CaughtPenalty
    {
        get => values.CaughtPenalty;
        set => Set(values with { CaughtPenalty = value });
    }

    internal decimal? Penalty
    {
        get => values.Penalty;
        set => Set(values with { Penalty = value });
    }

    /// <summary>For every single hit into a wall.</summary>
    internal decimal? WallPenalty
    {
        get => values.WallPenalty;
        set => Set(values with { WallPenalty = value });
    }

    /// <summary>For the enemies, as the four below.</summary>
    internal decimal? CatchReward
    {
        get => values.CatchReward;
        set => Set(values with { CatchReward = value });
    }

    internal decimal? CatchBonus
    {
        get => values.CatchBonus;
        set => Set(values with { CatchBonus = value });
    }

    internal decimal? ExitPenalty
    {
        get => values.ExitPenalty;
        set => Set(values with { ExitPenalty = value });
    }

    internal decimal? EnemyPenalty
    {
        get => values.EnemyPenalty;
        set => Set(values with { EnemyPenalty = value });
    }

    /// <inheritdoc cref="WallPenalty"/>
    internal decimal? EnemyWallPenalty
    {
        get => values.EnemyWallPenalty;
        set => Set(values with { EnemyWallPenalty = value });
    }

    /// <summary>
    /// What has a meaning in this training: a setting whose default is null has none, so its field is not shown and it is not sent.
    /// </summary>
    internal TrainingDefaultsDto Meaning => Conditions.Meaning;

    /// <summary>
    /// The default follows the settings until the user gives a threshold, also one that equals the default (see
    /// <see cref="KeepThreshold"/>).
    /// </summary>
    internal int? ThresholdPercent
    {
        get => Conditions.ThresholdPercent;
        set
        {
            if (value != ThresholdPercent)
            {
                FollowWithName();
            }

            values = values with { OwnThresholdPercent = value, HasOwnThreshold = true };
        }
    }

    /// <summary>The number for all stages. They get it with <see cref="ApplyEpisodesPerStage"/>.</summary>
    internal int? EpisodesPerStage { get; set; }

    /// <summary>Null: Host draws it.</summary>
    internal long? Seed
    {
        get;
        set
        {
            if (value != field)
            {
                field = value;
                FollowWithName();
            }
        }
    }

    /// <summary>In the order in which they will be sent.</summary>
    internal IReadOnlyList<TrainingStageFields> Stages => stages;

    /// <summary>The stages have the mark <em>With enemies</em>. Otherwise all have the enemies, or there are none.</summary>
    internal bool HasMarks => Conditions.HasMarks;

    /// <summary>What marks a stage without enemies in a training with them. It does not count for the early end.</summary>
    internal int? ThresholdWithoutEnemies => HasMarks ? Options.ThresholdPercentWithoutEnemies : null;

    /// <summary>
    /// Only for <see cref="ProposeAsync"/>, as is the height. Not sent with the training, and never an obstacle for its start.
    /// </summary>
    internal int? ProposalWidth { get; set; }

    internal int? ProposalHeight { get; set; }

    internal bool CanAddStage => !IsLocked && stages.Count < Options.Stages.Max;

    internal bool CanRemoveStage => !IsLocked && stages.Count > Options.Stages.Min;

    internal bool CanPropose => !IsLocked && Trainings[0].IsQueryValid(ProposalWidth, ProposalHeight);

    /// <summary>
    /// The rows are still those of the last proposal, but the settings give others now. With enemies who learns, their number, their
    /// distance, both speeds and the block share count. Without enemies nothing does: another speed never changes a row (spec 0015).
    /// Not with more enemies than the map has room for either: a field says so, and Host would refuse it.
    /// </summary>
    internal bool NeedsProposal
    {
        get
        {
            var first = Trainings[0];
            return !IsLocked && first.GetQuery(asked.Width, asked.Height) != asked
                && (HasEnemies || AsksForEnemies(asked))
                && first.IsQueryValid(asked.Width, asked.Height)
                && !first.HasTooManyEnemies(asked.Width!.Value, asked.Height!.Value)
                && !AreStagesChanged();
        }
    }

    /// <summary>
    /// Without what varies, and without the number of the training or experiment, which is not known before the start.
    /// </summary>
    internal string NameOfHost
    {
        get
        {
            var largest = GetLargest(stages);
            var learner = !HasEnemies ? null : Mode.Sides.Count > 1 ? "both" : HeroLearns ? "hero" : "enemies";
            var (radius, speed) = HeroLearns
                ? (GetPart(VaryingSettings.VisionRadius, "r", VisionRadius), GetPart(VaryingSettings.ActorSpeed, "s", ActorSpeed))
                : (GetPart(VaryingSettings.EnemyVisionRadius, "r", EnemyVisionRadius),
                    GetPart(VaryingSettings.EnemySpeed, "s", EnemySpeed));
            string?[] parts =
            [
                "PPO", learner, largest is null ? null : TrainingTexts.GetSize(largest.Width, largest.Height),
                GetPart(VaryingSettings.BlockSharePercent, "b", BlockSharePercent), radius, speed,
                HasEnemies && !Varies(VaryingSettings.EnemyValue)
                    ? $"e{new EnemyAmount(EnemyWay, EnemyValue!.Value).ToShortText()}"
                        + (stages.Any(stage => stage is { WithEnemies: true, TypedEnemyCount: not null }) ? "m" : "")
                    : null,
            ];
            return string.Join(' ', parts.OfType<string>());

            string? GetPart(string setting, string letter, int? value) => Varies(setting) ? null : $"{letter}{value}";
        }
    }

    internal decimal? HalfwayReward => HalfwayRewards is { IsOne: true } rewards ? rewards.Min : null;

    internal decimal? HalfwayCatchReward => HalfwayCatchRewards is { IsOne: true } rewards ? rewards.Min : null;

    /// <summary><see cref="TrainingConditions.HalfwayReward"/>, and null while Host refuses one of the two values.</summary>
    internal ValueRange<decimal>? HalfwayRewards => GetRange((training, variant) =>
        IsWrong(VaryingSettings.ExitReward, variant, () => GetExitRewardError(ExitReward))
            || IsWrong(VaryingSettings.Penalty, variant, () => GetPenaltyError(Penalty))
            ? null
            : training.HalfwayReward);

    /// <summary><see cref="TrainingConditions.HalfwayCatchReward"/>, as above.</summary>
    internal ValueRange<decimal>? HalfwayCatchRewards => GetRange((training, variant) =>
        IsWrong(VaryingSettings.EnemyCatchReward, variant, () => GetCatchRewardError(CatchReward))
            || IsWrong(VaryingSettings.EnemyPenalty, variant, () => GetEnemyPenaltyError(EnemyPenalty))
            ? null
            : training.HalfwayCatchReward);

    internal bool IsSending { get; private set; }

    /// <summary>Why the last start was refused or is not confirmed.</summary>
    internal ApiException? Failure { get; private set; }

    /// <summary>
    /// What the last start of an experiment was refused for and no field shows, with the name of its place. A start of one training
    /// has none.
    /// </summary>
    internal IReadOnlyList<string> UnplacedErrors { get; private set; } = [];

    /// <summary>It is not known whether a training or an experiment was created. Only the same start can be sent again.</summary>
    internal bool IsNotConfirmed => Failure is { IsUnconfirmed: true };

    /// <summary>A start is on its way, or its outcome is not known.</summary>
    internal bool HasOpenStart => IsSending || IsNotConfirmed;

    /// <summary>The stages are being proposed.</summary>
    internal bool IsProposing { get; private set; }

    /// <summary>Why the last proposal failed.</summary>
    internal ApiException? ProposalFailure { get; private set; }

    /// <summary>
    /// Why no stages could be proposed for this number of enemies. It is no error of the value: the stages that are there can be right
    /// with it. Null as soon as a setting has changed that the proposal depends on.
    /// </summary>
    internal string? ProposalRemark =>
        ProposalFailure is { } failure && Trainings[0].GetQuery(asked.Width, asked.Height) == asked
            && (failure.GetFieldError("enemyCount") ?? failure.GetFieldError("enemyValue")) is { } reason
            ? $"No stages for {TrainingTexts.GetSize(asked.Width, asked.Height)} were proposed: {reason}"
            : null;

    /// <summary>Nothing can be sent, and no row changed.</summary>
    internal bool IsLocked => HasOpenStart || IsProposing;

    /// <summary>
    /// The settings above the stages cannot be changed. While a proposal is read that a change of them has asked for, they can: the
    /// user is on the way to the next field.
    /// </summary>
    internal bool AreSettingsLocked => HasOpenStart || (IsProposing && !isFollowing);

    /// <summary>For the stages that the form begins with.</summary>
    internal static ProposedStagesQueryDto GetFirstQuery(OptionsDto options) => new()
    {
        Width = options.Training.ProposalWidth.Default,
        Height = options.Training.ProposalHeight.Default,
        ActorSpeed = options.Training.ActorSpeed.Default,
        Learns = options.Training.Modes[0].Learns,
        EnemyWay = FirstEnemyWay.ToString(),
        EnemyValue = options.Enemies.Value.Default,
        EnemySpeed = options.Enemies.Speed.Default,
        EnemyDistance = options.Enemies.Distance.Default,
        BlockSharePercent = options.Training.BlockSharePercent.Default,
    };

    /// <summary>
    /// A mode that needs enemies gets one when there is none. So does every mode while their value varies: a common 0 from a mode that
    /// was not possible without enemies would otherwise take away their rows.
    /// </summary>
    /// <param name="learns">The name of one of <see cref="TrainingOptionsDto.Modes"/>.</param>
    internal void SetMode(string learns)
    {
        if (learns == Mode.Learns)
        {
            return;
        }

        Mode = Options.Modes.Single(mode => mode.Learns == learns);
        if (NeedsEnemies && EnemyValue is null or 0)
        {
            values = values with { EnemyValue = 1 };
        }

        FollowWithName();
    }

    /// <summary>The value stays, also when it is not possible in the other way: then it is an error.</summary>
    internal void SetEnemyWay(EnemyWay way)
    {
        if (way != EnemyWay)
        {
            EnemyWay = way;
            FollowWithName();
        }
    }

    internal void SetEnemyValue(decimal? value) => Set(values with { EnemyValue = value });

    /// <summary>The user has typed in the field of the threshold, perhaps the number that stands there already.</summary>
    internal void KeepThreshold() =>
        values = values with { OwnThresholdPercent = ThresholdPercent, HasOwnThreshold = true };

    /// <summary>
    /// The switch <em>Several variants</em>. The two kinds of starts are different requests, so a refusal of the other one goes.
    /// </summary>
    internal void SetHasVariants(bool hasVariants)
    {
        if (hasVariants != Variants.IsOn && !AreSettingsLocked)
        {
            Variants.Switch(hasVariants);
            DropFailure();
            FollowWithName();
        }
    }

    internal void SetVariantCount(int? count)
    {
        if (count != Variants.TypedCount)
        {
            Variants.SetCount(count, GetCommonCell);
            FollowWithName();
        }
    }

    /// <summary>What Host said about their number.</summary>
    internal string? GetCountRefusal(int? count) =>
        sent?.Start is ExperimentStart start && start.Experiment.Variants == count ? Failure?.GetFieldError("variants") : null;

    /// <param name="setting">One of <see cref="AvailableSettings"/>.</param>
    internal void AddVarying(string setting)
    {
        if (!AreSettingsLocked && AvailableSettings.Contains(setting))
        {
            Variants.Add(setting, EnemyWay, GetCommonCell);
            FollowWithName();
        }
    }

    internal void RemoveVarying(VaryingRow row)
    {
        if (!AreSettingsLocked)
        {
            Variants.Remove(row);
            FollowWithName();
        }
    }

    /// <param name="row">Not of a brain.</param>
    /// <param name="variant">From 0, as everywhere in this class.</param>
    /// <param name="number">As it stands in the field.</param>
    internal void SetNumber(VaryingRow row, int variant, decimal? number)
    {
        if (IsThere(row, variant) && row.Cells[variant].Number != number)
        {
            row.Cells[variant] = row.Cells[variant] with { Number = number };
            FollowWithName();
        }
    }

    /// <summary>
    /// Chooses the brain of a variant. Unlike with the common brain, the radius of a model does not stay when another one is chosen:
    /// the variant has the radius from before again.
    /// </summary>
    internal void Choose(VaryingRow row, int variant, BrainChoice choice, ModelList models)
    {
        if (IsThere(row, variant) && row.Cells[variant].Brain != choice)
        {
            var side = row.Field.Side!;
            var training = GetVariant(variant);
            var shown = side == ActorSides.Hero ? training.VisionRadius : training.EnemyVisionRadius;
            row.Cells[variant] = new VaryingCell(
                Brain: choice,
                RadiusOfModel: choice.ModelId is null ? null : models.Find(choice.ModelId, side)?.VisionRadius ?? shown);
            FollowWithName();
        }
    }

    /// <summary>
    /// The user has changed a setting or a stage: a typed name counts only when typing it was the last change. Not called for
    /// stages that follow the settings by themselves. An automatic proposal that is being read is outdated by it, and
    /// rows of settings that do not vary any more in such a training go.
    /// </summary>
    internal void FollowWithName()
    {
        version++;
        RemoveRowsThatDoNotFit();
        if (!KeepsName)
        {
            ownName = null;
        }
    }

    /// <summary>The vision radius of a model comes with it, and stays when another brain is chosen afterwards.</summary>
    internal void Choose(BrainChoice choice, ModelList models)
    {
        if (choice == Brain)
        {
            return;
        }

        var shown = VisionRadius;
        Set(choice.ModelId is null
            ? values with { Brain = choice, OwnVisionRadius = shown }
            : values with
            {
                Brain = choice,
                ModelVisionRadius = models.Find(choice.ModelId, ActorSides.Hero)?.VisionRadius ?? shown,
            });
    }

    /// <summary><see cref="Choose"/> for the enemies.</summary>
    internal void ChooseForEnemies(BrainChoice choice, ModelList models)
    {
        if (choice == EnemyBrain)
        {
            return;
        }

        var shown = EnemyVisionRadius;
        Set(choice.ModelId is null
            ? values with { EnemyBrain = choice, OwnEnemyVisionRadius = shown }
            : values with
            {
                EnemyBrain = choice,
                ModelEnemyVisionRadius = models.Find(choice.ModelId, ActorSides.Enemy)?.VisionRadius ?? shown,
            });
    }

    internal decimal? GetPenaltyPerStep(TrainingStageFields stage, string side) =>
        GetPenaltiesPerStep(stage, side) is { IsOne: true } penalties ? penalties.Min : null;

    /// <summary><see cref="TrainingConditions.GetPenaltyPerStep"/>, and null while Host refuses the penalty.</summary>
    internal ValueRange<decimal>? GetPenaltiesPerStep(TrainingStageFields stage, string side) => GetRange((training, variant) =>
        (side == ActorSides.Hero
            ? IsWrong(VaryingSettings.Penalty, variant, () => GetPenaltyError(Penalty))
            : IsWrong(VaryingSettings.EnemyPenalty, variant, () => GetEnemyPenaltyError(EnemyPenalty)))
            ? null
            : training.GetPenaltyPerStep(stage, side));

    /// <summary>A value of every training that would be started, calculated with all its values.</summary>
    internal ValueRange<T>? GetRange<T>(Func<TrainingConditions, T?> get)
        where T : struct, IComparable<T> =>
        ValueRange.Of(Trainings.Select(get));

    /// <summary>
    /// <see cref="TrainingConditions.GetHighestWallCost"/> in words. Null without a price, and while Host refuses it.
    /// </summary>
    internal string? GetHighestWallCost(string side)
    {
        var costs = Trainings.Select((training, variant) =>
            (side == ActorSides.Hero
                ? IsWrong(VaryingSettings.WallPenalty, variant, () => GetWallPenaltyError(WallPenalty))
                : IsWrong(VaryingSettings.EnemyWallPenalty, variant, () => GetEnemyWallPenaltyError(EnemyWallPenalty)))
                ? null
                : training.GetHighestWallCost(side)).Distinct().ToList();
        return ValueRange.Of(costs.Select(cost => cost?.Price * cost?.Turns * cost?.Speed)) is not { } range || range.Min == 0 ? null
            : costs is [{ } one] ? TrainingTexts.GetHighestWallCost(one.Price, one.Turns, one.Speed)
            : TrainingTexts.GetHighestWallCost(range);
    }

    /// <summary>The most enemies that have room in a stage. Null while it is not known.</summary>
    internal string? GetHintOfRoom(TrainingStageFields stage)
    {
        var rooms = Trainings.Select(training => training.GetEnemyRoom(stage)).ToList();
        return rooms.Exists(room => room?.Hint is null) ? null
            : rooms.Select(room => room!.Hint).Distinct().Count() == 1 ? rooms[0]!.Hint
            : $"at most {rooms.Min(room => room!.Limit)} to {rooms.Max(room => room!.Limit)}";
    }

    /// <summary>
    /// What is wrong with a number in the table, for the variant as the training that it will be. Of a whole number only what a value
    /// within its limits can have. Null also for a cell that is not there any more: its field is still checked until it is drawn again.
    /// </summary>
    internal string? GetNumberError(VaryingRow row, int variant, decimal? number)
    {
        if (!IsThere(row, variant))
        {
            return null;
        }

        var training = GetVariant(variant);
        var error = row.Setting switch
        {
            VaryingSettings.EnemyValue => training.GetEnemyValueError(number),
            VaryingSettings.EnemyDistance => training.GetEnemyDistanceError((int?)number),
            _ => row.Field.RewardLimits is null ? null : training.GetError(row.Setting, number),
        };
        return error ?? GetCellRefusal(row, variant, row.Cells[variant] with { Number = number });
    }

    /// <summary>The same for a brain.</summary>
    internal string? GetBrainError(VaryingRow row, int variant, BrainChoice? choice, ModelList models)
    {
        if (!IsThere(row, variant))
        {
            return null;
        }

        var refusal = GetCellRefusal(row, variant, row.Cells[variant] with { Brain = choice });
        return (row.Field.Side == ActorSides.Hero ? HeroBrains : EnemyBrains).GetError(choice, models, _ => refusal, _ => refusal);
    }

    /// <summary>Why the variants cannot be started, apart from the errors at the fields. Null also for one training.</summary>
    internal string? GetVariantsError() => !Variants.IsOn ? null
        : Variants.Rows.Count == 0 ? "Add at least one setting that varies."
        : HasNoEffect ? RemarkOfTypedNumbers
        : null;

    /// <summary>The value of the enemies varies, but is used in no stage.</summary>
    internal bool HasNoEffect => Varies(VaryingSettings.EnemyValue)
        && stages.Exists(stage => stage.WithEnemies)
        && stages.TrueForAll(stage => !stage.WithEnemies || stage.TypedEnemyCount is not null);

    /// <summary>In which stages a value of the enemies that varies changes nothing. Null: in none.</summary>
    internal string? RemarkOfTypedNumbers
    {
        get
        {
            var typed = stages.Index().Where(row => row.Item is { WithEnemies: true, TypedEnemyCount: not null })
                .Select(row => $"{row.Index + 1}").ToList();
            return !Varies(VaryingSettings.EnemyValue) || typed.Count == 0 ? null
                : HasNoEffect ? "No effect: every stage with enemies has a typed number. Set one of them back, or remove this setting."
                : typed.Count == 1 ? $"No effect in stage {typed[0]}, where the number is typed."
                : $"No effect in stages {VariantTexts.Join(typed)}, where the numbers are typed.";
        }
    }

    /// <summary>What is probably not meant, but can be started.</summary>
    internal IReadOnlyList<string> GetVariantWarnings()
    {
        if (!Variants.IsOn || Variants.Rows.Count == 0)
        {
            return [];
        }

        // As numbers: 1 and 1.00 are equal. The radius is that of the model where a model plays. An empty field is an error already.
        var trainings = Trainings;
        var rows = Variants.Rows.Select(row => (row.Setting, Values: trainings.Select((training, variant) =>
            row.Field.IsBrain ? row.Cells[variant].Brain!.ToString() : row.Field.Get(training)?.ToString("G29", Format.Culture))
            .ToList())).ToList();
        if (rows.Exists(row => row.Values.Contains(null)))
        {
            return [];
        }

        return
        [
            .. rows.Where(row => row.Values.Distinct().Count() == 1)
                .Select(row => $"{SettingTexts.GetVaryingLabel(row.Setting)}: the same value in every variant."),
            .. Enumerable.Range(0, trainings.Count)
                .GroupBy(variant => string.Join('|', rows.Select(row => row.Values[variant])), variant => variant + 1)
                .Where(equal => equal.Count() > 1)
                .Select(equal => $"{VariantTexts.GetNames([.. equal])} are equal."),
        ];
    }

    /// <summary>Null while a number of episodes is not valid.</summary>
    internal string? SizeOfExperiment
    {
        get
        {
            if (stages.Exists(stage => !TrainingStageFields.IsWithin(Options.Episodes, stage.Episodes)))
            {
                return null;
            }

            var episodes = stages.Sum(stage => (long)stage.Episodes!.Value);
            return $"{Variants.Count} trainings, at least {Format.Count(episodes)} episodes each, "
                + $"{Format.Count(episodes * Variants.Count)} in all"
                + (Meaning.ThresholdPercent is null ? "." : ", or fewer when a training ends early.");
        }
    }

    /// <summary>
    /// Fills a new form with the settings of a training, as it was started. Its name is not taken: names are unique.
    /// </summary>
    /// <returns>What could not be taken over.</returns>
    internal IReadOnlyList<string> FillWith(TrainingDto training)
    {
        List<string> remarks = [];
        Mode = Options.Modes.Single(mode => mode.Learns == training.Learns);
        LearningsPerPhase = training.LearningsPerPhase ?? LearningsPerPhase;
        BlockSharePercent = training.BlockSharePercent;
        ActorSpeed = training.ActorSpeed;
        Seed = training.Seed;

        // What the training does not have keeps its default, for when the mode is changed.
        if (training.Brain is not null)
        {
            values = values with
            {
                Brain = training.ModelDeleted ? new BrainChoice(Brain: null) : new BrainChoice(training.Brain, training.ModelId),
            };
        }

        if (training.ModelDeleted)
        {
            remarks.Add(EpisodeValues.GetRemarkOfDeleted(ActorSides.Hero, training.ModelName));
        }

        values = IsVisionRadiusFixed
            ? values with { ModelVisionRadius = training.VisionRadius }
            : values with { OwnVisionRadius = training.VisionRadius };

        FillWith(training.Enemies, remarks);
        ExitReward = training.ExitReward ?? ExitReward;
        CaughtPenalty = training.CaughtPenalty ?? CaughtPenalty;
        Penalty = training.Penalty ?? Penalty;
        WallPenalty = training.WallPenalty ?? WallPenalty;
        CatchReward = training.EnemyRewards?.CatchReward ?? CatchReward;
        CatchBonus = training.EnemyRewards?.CatchBonus ?? CatchBonus;
        ExitPenalty = training.EnemyRewards?.ExitPenalty ?? ExitPenalty;
        EnemyPenalty = training.EnemyRewards?.Penalty ?? EnemyPenalty;
        EnemyWallPenalty = training.EnemyRewards?.WallPenalty ?? EnemyWallPenalty;
        if (training.ThresholdPercent is { } threshold)
        {
            ThresholdPercent = threshold;
        }

        // They count as changed by the user, so no proposal replaces them by itself.
        proposed = [];
        stages.Clear();
        stages.AddRange(training.Stages.Select(stage => new TrainingStageFields(
            this,
            stage.Width,
            stage.Height,
            stage.EpisodesToPlay,
            stage.MaxTurns,
            stage.WithEnemies || !HasEnemies,
            stage.IsEnemyCountTyped ? stage.EnemyCount : null)));
        EpisodesPerStage = appliedEpisodes = Mode.Episodes;
        var largest = training.Stages.MaxBy(stage => stage.Width * stage.Height);

        // The stages can be smaller than any proposal.
        (ProposalWidth, ProposalHeight) = (
            largest is null ? null : Math.Max(Options.ProposalWidth.Min, largest.Width),
            largest is null ? null : Math.Max(Options.ProposalHeight.Min, largest.Height));
        asked = Trainings[0].GetQuery(ProposalWidth, ProposalHeight);
        return remarks;
    }

    /// <summary>
    /// Fills a new form with the variants of an experiment that are left, numbered anew from 1 in their order. When it is only one, the
    /// form has the settings of this training.
    /// </summary>
    /// <inheritdoc cref="FillWith(TrainingDto)"/>
    internal IReadOnlyList<string> FillWith(ExperimentDto experiment)
    {
        var trainings = experiment.Variants.OrderBy(variant => variant.Variant).Select(variant => variant.Training).ToList();
        var remarks = FillWith(trainings[0]);
        if (trainings.Count < Options.Variants.Min)
        {
            return remarks;
        }

        var rows = experiment.VaryingSettings.Where(VaryingField.IsKnown).Select(VaryingField.Of).ToList();
        foreach (var side in rows.Where(field => field.IsBrain).Select(field => field.Side!))
        {
            remarks = [.. remarks.Except(GetRemarksOfDeleted(trainings[0], side)), .. GetRemarksOfVariants(trainings, side)];

            // The radius of a model is no setting, so that of the first variant without one is the common one.
            var radius = trainings.Select(training => SavedSettings.GetBrain(training, side))
                .FirstOrDefault(brain => brain is { ModelId: null })?.VisionRadius;
            var defaults = TrainingValues.GetDefaults(allOptions);
            values = side == ActorSides.Hero
                ? values with { OwnVisionRadius = radius ?? defaults.OwnVisionRadius }
                : values with { OwnEnemyVisionRadius = radius ?? defaults.OwnEnemyVisionRadius };
        }

        Variants.Fill(
            trainings.Count,
            rows.Select(field => new VaryingRow(field.Setting, trainings.Select(training => GetCell(field, training)))),
            EnemyWay);

        // A row of a radius has no meaning any more when only variants with a model are left.
        RemoveRowsThatDoNotFit();
        asked = Trainings[0].GetQuery(ProposalWidth, ProposalHeight);
        return remarks;
    }

    /// <summary>Sends the fields as a new start, of one training or of an experiment.</summary>
    /// <returns>Null when it failed, see <see cref="Failure"/>.</returns>
    internal Task<StartedRun?> StartAsync()
    {
        var training = ToDto();
        if (!Variants.IsOn)
        {
            return SendAsync(new SentStart(new TrainingStart(training), training, training.Name, [.. stages], [], []));
        }

        var experiment = ToExperiment(training);
        return SendAsync(new SentStart(
            new ExperimentStart(experiment),
            experiment.Training!,
            experiment.Name,
            [.. stages],
            [.. Variants.Rows.Select(row => (row, (IReadOnlyList<VaryingCell>)[.. row.Cells]))],
            [.. Enumerable.Range(0, Variants.Count).Select(GetMapsOfVariant)]));
    }

    /// <summary>Sends exactly the same start with the same key again.</summary>
    /// <inheritdoc cref="StartAsync"/>
    internal Task<StartedRun?> TryAgainAsync() => SendAsync(sent!);

    /// <summary>The refused values can be sent again, and a start that is not confirmed is given up.</summary>
    internal void DropFailure() => (Failure, UnplacedErrors) = (null, []);

    /// <summary>
    /// Replaces all stages by those that Host proposes. The form is locked until the answer is there. When it fails, the stages
    /// stay as they are, see <see cref="ProposalFailure"/>.
    /// </summary>
    /// <param name="read">Asks Host.</param>
    internal Task ProposeAsync(Func<ProposedStagesQueryDto, Task<IReadOnlyList<ProposedStageDto>>> read) =>
        CanPropose ? ProposeAsync(Trainings[0].GetQuery(ProposalWidth, ProposalHeight), read) : Task.CompletedTask;

    /// <summary>
    /// The same after a change of the settings, for the size of the last proposal and only while <see cref="NeedsProposal"/>, also
    /// when the settings change again meanwhile. An answer that comes after any change of a setting or a row is dropped.
    /// </summary>
    /// <inheritdoc cref="ProposeAsync(Func{ProposedStagesQueryDto, Task{IReadOnlyList{ProposedStageDto}}})"/>
    internal async Task FollowSettingsAsync(Func<ProposedStagesQueryDto, Task<IReadOnlyList<ProposedStageDto>>> read)
    {
        while (NeedsProposal)
        {
            isFollowing = true;
            try
            {
                await ProposeAsync(Trainings[0].GetQuery(asked.Width, asked.Height), read);
            }
            finally
            {
                isFollowing = false;
            }
        }
    }

    /// <summary>Puts a copy of the stage under it.</summary>
    internal void AddBelow(TrainingStageFields stage)
    {
        if (CanAddStage)
        {
            stages.Insert(stages.IndexOf(stage) + 1, new TrainingStageFields(stage));
            FollowWithName();
        }
    }

    internal void Remove(TrainingStageFields stage)
    {
        if (CanRemoveStage && stages.Remove(stage))
        {
            FollowWithName();
        }
    }

    /// <summary>
    /// Gives <see cref="EpisodesPerStage"/> to all stages. Only when it is valid and not what they have got last: a stage that
    /// was changed alone after that keeps its number.
    /// </summary>
    internal void ApplyEpisodesPerStage()
    {
        if (TakeEpisodesPerStage())
        {
            foreach (var stage in stages)
            {
                stage.Episodes = appliedEpisodes;
            }
        }
    }

    internal string? GetNameError(string? name)
    {
        if (KeepsName && string.IsNullOrEmpty(name))
        {
            return "Enter a name or switch off Keep my name";
        }

        // As it is sent: the name of Host is not.
        var value = name == Name ? ownName : string.IsNullOrEmpty(name) ? null : name;
        return value is not null && (value.Length > MaxNameLength || value.Trim() != value)
            ? $"Must be at most {MaxNameLength} characters without spaces at its ends."
            : Failure is null || value != sent!.Name ? null
            : Failure.Code switch
            {
                ErrorCodes.TrainingNameTaken => ErrorTexts.Get(ErrorCodes.TrainingNameTaken),
                ErrorCodes.ExperimentNameTaken => ErrorTexts.Get(Failure),
                _ => Failure.GetFieldError("name"),
            };
    }

    internal string? GetBrainError(BrainChoice? choice, ModelList models) => HeroBrains.GetError(
        choice,
        models,
        id => GetRefusal("modelId", sent => sent.ModelId, id),
        brain => GetRefusal("brain", sent => sent.Brain, brain));

    internal string? GetEnemyBrainError(BrainChoice? choice, ModelList models) => EnemyBrains.GetError(
        choice,
        models,
        id => GetRefusal("enemies.modelId", sent => sent.Enemies?.ModelId, id),
        brain => GetRefusal("enemies.brain", sent => sent.Enemies?.Brain, brain));

    internal string? GetEnemyWayError(EnemyWay way) =>
        GetRefusal("enemies.way", sent => EnemyAmounts.GetWay(sent.Enemies?.Way), way);

    internal string? GetEnemyValueError(decimal? value) =>
        GetErrorOfTrainings(training => training.GetEnemyValueError(value))
            ?? GetRefusal(
                EnemyAmounts.GetField(EnemyWay),
                sent => (EnemyAmounts.Get(sent.Enemies), GetMaps(sent)),
                (new EnemyAmount(EnemyWay, value!.Value), GetMaps(WithoutVarying(ToDto()))));

    internal string? GetEnemyDistanceError(int? distance) =>
        GetErrorOfTrainings(training => training.GetEnemyDistanceError(distance))
            ?? GetRefusal("enemies.distance", sent => sent.Enemies?.Distance, distance);

    internal string? GetEnemyCountError(TrainingStageFields stage, decimal? typed) =>
        GetErrorOfTrainings(training => training.GetEnemyCountError(stage, typed))
            ?? GetStageRefusal(
                stage,
                "enemyCount",
                (training, sent) =>
                    ((decimal?)sent.EnemyCount, sent.Width, sent.Height, training.BlockSharePercent, training.Enemies?.Distance),
                (typed, stage.Width, stage.Height, Varies(VaryingSettings.BlockSharePercent) ? null : BlockSharePercent,
                    Varies(VaryingSettings.EnemyDistance) ? null : EnemyDistance));

    internal string? GetExitRewardError(decimal? value) =>
        Conditions.GetError(VaryingSettings.ExitReward, value) ?? GetRefusal("exitReward", sent => sent.ExitReward, value);

    internal string? GetCaughtPenaltyError(decimal? value) =>
        Conditions.GetError(VaryingSettings.CaughtPenalty, value) ?? GetRefusal("caughtPenalty", sent => sent.CaughtPenalty, value);

    internal string? GetPenaltyError(decimal? value) =>
        Conditions.GetError(VaryingSettings.Penalty, value) ?? GetRefusal("penalty", sent => sent.Penalty, value);

    internal string? GetWallPenaltyError(decimal? value) => Conditions.GetError(VaryingSettings.WallPenalty, value)
        ?? GetRefusal("wallPenalty", sent => sent.WallPenalty, value);

    internal string? GetCatchRewardError(decimal? value) => Conditions.GetError(VaryingSettings.EnemyCatchReward, value)
        ?? GetRefusal("enemyRewards.catchReward", sent => sent.EnemyRewards?.CatchReward, value);

    internal string? GetCatchBonusError(decimal? value) => Conditions.GetError(VaryingSettings.EnemyCatchBonus, value)
        ?? GetRefusal("enemyRewards.catchBonus", sent => sent.EnemyRewards?.CatchBonus, value);

    internal string? GetExitPenaltyError(decimal? value) => Conditions.GetError(VaryingSettings.EnemyExitPenalty, value)
        ?? GetRefusal("enemyRewards.exitPenalty", sent => sent.EnemyRewards?.ExitPenalty, value);

    internal string? GetEnemyPenaltyError(decimal? value) => Conditions.GetError(VaryingSettings.EnemyPenalty, value)
        ?? GetRefusal("enemyRewards.penalty", sent => sent.EnemyRewards?.Penalty, value);

    internal string? GetEnemyWallPenaltyError(decimal? value) => Conditions.GetError(VaryingSettings.EnemyWallPenalty, value)
        ?? GetRefusal("enemyRewards.wallPenalty", sent => sent.EnemyRewards?.WallPenalty, value);

    internal string? GetTurnsError(TrainingStageFields stage, int? turns) =>
        GetErrorOfTrainings(training => training.GetTurnsError(stage, turns))
            ?? GetStageRefusal(stage, "maxTurns", sent => sent.MaxTurns, turns);

    internal string? GetMarksError() => Conditions.GetMarksError();

    /// <summary>What the server said about a value of a stage, wherever its row is now.</summary>
    internal string? GetStageRefusal<T>(
        TrainingStageFields stage, string field, Func<StartTrainingStageDto, T> getSent, T value) =>
        GetStageRefusal(stage, field, (_, sent) => getSent(sent), value);

    /// <inheritdoc cref="Refusal.GetError"/>
    internal string? GetRefusal<T>(string field, Func<StartTrainingDto, T> getSent, T value) =>
        Failure is null ? null : new Refusal(sent!.Training, Failure).GetError($"{sent.Path}{field}", getSent, value);

    /// <summary>Everything that the numbers of the enemies depend on, except the setting itself. To compare two starts.</summary>
    private static string GetMaps(StartTrainingDto training)
    {
        var stages = training.Stages!.Select(stage => $"{stage!.Width}x{stage.Height} {stage.WithEnemies} {stage.EnemyCount}");
        return $"{training.BlockSharePercent} {training.Enemies?.Distance}: {string.Join(", ", stages)}";
    }

    private string? GetStageRefusal<T>(
        TrainingStageFields stage, string field, Func<StartTrainingDto, StartTrainingStageDto, T> getSent, T value)
    {
        for (var index = 0; index < sent?.Stages.Count; index++)
        {
            if (sent.Stages[index] == stage)
            {
                return GetRefusal($"stages[{index}].{field}", sent => getSent(sent, sent.Stages![index]!), value);
            }
        }

        // It was added after the start.
        return null;
    }

    /// <summary>
    /// What Host said about a cell, wherever its row is now. A number of enemies was refused for its maps, as that of one training.
    /// </summary>
    private string? GetCellRefusal(VaryingRow row, int variant, VaryingCell cell)
    {
        var index = Failure is null ? -1 : sent!.Rows.ToList().FindIndex(item => item.Row == row);
        return index >= 0 && variant < sent!.Rows[index].Cells.Count && sent.Rows[index].Cells[variant] == cell
            && (row.Setting != VaryingSettings.EnemyValue || sent.Maps[variant] == GetMapsOfVariant(variant))
            ? Failure!.GetFieldError(ExperimentPaths.GetCell(index, row.Field.IsBrain, variant))
            : null;
    }

    /// <summary>Everything that the number of the enemies in a variant depends on, except their value.</summary>
    private string GetMapsOfVariant(int variant)
    {
        var values = Variants.GetValues(this.values, variant);
        return $"{EnemyWay} {values.BlockSharePercent} {values.EnemyDistance}: {GetMaps(ToDto())}";
    }

    /// <summary>
    /// Only here the common value of the enemies counts also while it varies: without enemies their rows go, that of the value too.
    /// While it is empty, nobody knows yet whether there will be any.
    /// </summary>
    private void RemoveRowsThatDoNotFit()
    {
        if (Variants.IsOn)
        {
            var meaning = EnemyValue is null or > 0 ? Mode.WithEnemies : Mode.WithoutEnemies ?? Mode.WithEnemies;
            Variants.RemoveWhatDoesNotFit([.. GetPossible(meaning)], EnemyWay);
        }
    }

    /// <summary>A radius only where a brain without a model plays in at least one variant.</summary>
    private IEnumerable<string> GetPossible(TrainingDefaultsDto meaning) => meaning.VaryingSettings.Where(setting =>
        VaryingField.IsKnown(setting)
        && !(VaryingField.Of(setting) is { IsVisionRadius: true, Side: { } side }
            && (PlaysOnlyWithModels(side) || (side == ActorSides.Hero ? IsVisionRadiusFixed : IsEnemyVisionRadiusFixed))));

    /// <summary>The common radius belongs to the variants without a model, so a common model from before the row does not hide it.</summary>
    private TrainingValues WithoutVaryingModels() => values with
    {
        Brain = Varies(VaryingSettings.ActorBrain) ? values.Brain with { ModelId = null } : values.Brain,
        EnemyBrain = Varies(VaryingSettings.EnemyBrain) ? values.EnemyBrain with { ModelId = null } : values.EnemyBrain,
    };

    private TrainingConditions GetVariant(int variant) => new(
        allOptions, Mode, EnemyWay, Variants.GetValues(values, variant), stages, Varies(VaryingSettings.EnemyValue));

    private VaryingCell GetCommonCell(VaryingField field) => !field.IsBrain ? new VaryingCell(field.Get(Conditions))
        : field.Side == ActorSides.Hero
            ? new VaryingCell(Brain: values.Brain, RadiusOfModel: values.ModelVisionRadius)
            : new VaryingCell(Brain: values.EnemyBrain, RadiusOfModel: values.ModelEnemyVisionRadius);

    /// <summary>The value that a training of an experiment was started with. Without a brain when its model is deleted.</summary>
    private VaryingCell GetCell(VaryingField field, TrainingDto training)
    {
        if (!field.IsBrain)
        {
            // Under the radius of a model is the common one, for when a simple brain is chosen.
            return new VaryingCell(field.IsVisionRadius && SavedSettings.GetBrain(training, field.Side!) is { ModelId: not null }
                ? field.Side == ActorSides.Hero ? values.OwnVisionRadius : values.OwnEnemyVisionRadius
                : SavedSettings.GetNumber(training, field.Setting));
        }

        return SavedSettings.GetBrain(training, field.Side!) switch
        {
            null or { IsModelDeleted: true } => new VaryingCell(Brain: new BrainChoice(Brain: null)),
            { ModelId: null } brain => new VaryingCell(Brain: new BrainChoice(brain.Brain)),
            var brain => new VaryingCell(Brain: new BrainChoice(brain.Brain, brain.ModelId), RadiusOfModel: brain.VisionRadius),
        };
    }

    private static IEnumerable<string> GetRemarksOfDeleted(TrainingDto training, string side) =>
        SavedSettings.GetBrain(training, side) is { IsModelDeleted: true } brain
            ? [EpisodeValues.GetRemarkOfDeleted(side, brain.ModelName)]
            : [];

    /// <summary>The same with the number that the variant has in the form.</summary>
    private static IEnumerable<string> GetRemarksOfVariants(IReadOnlyList<TrainingDto> trainings, string side) =>
        trainings.Index().SelectMany(row => GetRemarksOfDeleted(row.Item, side)
            .Select(remark => $"{VariantTexts.GetNames([row.Index + 1])}: {remark}"));

    private bool IsThere(VaryingRow row, int variant) =>
        Variants.IsOn && variant < Variants.Count && Variants.Rows.Contains(row);

    /// <summary>The value has an error of its own or was refused.</summary>
    private bool IsWrong(string setting, int variant, Func<string?> getCommonError) =>
        (Variants.IsOn && Variants.Find(setting) is { } row
            ? GetNumberError(row, variant, row.Cells[variant].Number)
            : getCommonError()) is not null;

    private ValueRange<decimal>? GetRange(Func<TrainingConditions, int, decimal?> get) => ValueRange.Of(Trainings.Select(get));

    /// <summary>The errors that all trainings have at one common field or stage, with the variants when not all have them.</summary>
    private string? GetErrorOfTrainings(Func<TrainingConditions, string?> get) =>
        VariantTexts.Combine([.. Trainings.Select(get)]);

    private void FillWith(EnemiesDto enemies, List<string> remarks)
    {
        EnemyWay = EnemyAmounts.GetWay(enemies.Way);
        values = values with { EnemyValue = enemies.Value ?? enemies.Count };
        EnemyDistance = enemies.Distance;
        EnemySpeed = enemies.Speed;
        if (enemies.Brain is not null)
        {
            values = values with
            {
                EnemyBrain = enemies.ModelDeleted ? new BrainChoice(Brain: null) : new BrainChoice(enemies.Brain, enemies.ModelId),
            };
        }

        if (enemies.ModelDeleted)
        {
            remarks.Add(EpisodeValues.GetRemarkOfDeleted(ActorSides.Enemy, enemies.ModelName));
        }

        values = IsEnemyVisionRadiusFixed
            ? values with { ModelEnemyVisionRadius = enemies.VisionRadius }
            : values with { OwnEnemyVisionRadius = enemies.VisionRadius };
    }

    /// <summary>The user changes a setting.</summary>
    private void Set(TrainingValues changed)
    {
        if (changed != values)
        {
            values = changed;
            FollowWithName();
        }
    }

    private static bool AsksForEnemies(ProposedStagesQueryDto query) => (query.EnemyValue ?? query.EnemyCount) > 0;

    private async Task ProposeAsync(
        ProposedStagesQueryDto query, Func<ProposedStagesQueryDto, Task<IReadOnlyList<ProposedStageDto>>> read)
    {
        // Without enemies their fields are hidden and can have any text, and the blocks count only for the room of the enemies.
        var sent = AsksForEnemies(query)
            ? query
            : query with { EnemySpeed = null, EnemyDistance = null, BlockSharePercent = null };
        var (last, lastFailure, askedVersion) = (asked, ProposalFailure, version);
        asked = query;
        ProposalFailure = null;
        IsProposing = true;
        try
        {
            var before = GetRows();
            var answer = await read(sent);
            if (IsOutdated())
            {
                Forget();
                return;
            }

            SetStages(answer);
            // Stages that only follow a setting are no change of the user, who can have typed a name meanwhile.
            if (!isFollowing && !GetRows().SequenceEqual(before))
            {
                FollowWithName();
            }
        }
        catch (ApiException exception)
        {
            if (IsOutdated())
            {
                Forget();
                return;
            }

            ProposalFailure = exception;
        }
        finally
        {
            IsProposing = false;
        }

        // Every form is locked while a proposal is read that the user has asked for.
        bool IsOutdated() => isFollowing && version != askedVersion;

        // As if it was never asked for, so it is asked for again when the rows still need it.
        void Forget() => (asked, ProposalFailure) = (last, lastFailure);
    }

    /// <summary>The first of those with the most cells, null when no stage has a valid size.</summary>
    private static TrainingStageFields? GetLargest(IEnumerable<TrainingStageFields> stages) =>
        stages.Where(stage => stage.Cells is not null).OrderByDescending(stage => stage.Cells).FirstOrDefault();

    private void SetStages(IReadOnlyList<ProposedStageDto> answer)
    {
        // Also a number in the field that the stages have not got yet.
        TakeEpisodesPerStage();
        if (!hasEpisodesOfUser && EpisodesPerStage == appliedEpisodes)
        {
            EpisodesPerStage = appliedEpisodes = Mode.Episodes;
        }

        proposed = answer;
        stages.Clear();
        stages.AddRange(answer.Select(stage =>
            new TrainingStageFields(this, stage.Width, stage.Height, GetEpisodes(stage), stage.MaxTurns, IsMarked(stage))));
    }

    /// <summary>
    /// The user has added, removed or changed rows. Not with <em>Episodes per stage</em>, which a new proposal gets too.
    /// </summary>
    private bool AreStagesChanged() =>
        !GetRows().SequenceEqual(
            proposed.Select(stage =>
                ((int?)stage.Width, (int?)stage.Height, GetEpisodes(stage), (int?)stage.MaxTurns, IsMarked(stage), (decimal?)null)));

    private (int? Width, int? Height, int? Episodes, int? MaxTurns, bool IsMarked, decimal? TypedEnemyCount)[] GetRows() =>
        [.. stages.Select(stage =>
            (stage.Width, stage.Height, stage.Episodes, stage.MaxTurns, stage.IsMarked, stage.TypedEnemyCount))];

    private int? GetEpisodes(ProposedStageDto stage) => hasEpisodesOfUser ? appliedEpisodes : stage.Episodes;

    /// <summary>Stages that were proposed without enemies at all have them when the user adds enemies later.</summary>
    private bool IsMarked(ProposedStageDto stage) => stage.WithEnemies || proposed.All(item => !item.WithEnemies);

    /// <returns>Whether <see cref="appliedEpisodes"/> is a new number.</returns>
    private bool TakeEpisodesPerStage()
    {
        if (EpisodesPerStage == appliedEpisodes
            || LimitTexts.GetErrorOfRequired(Options.Episodes, EpisodesPerStage) is not null)
        {
            return false;
        }

        appliedEpisodes = EpisodesPerStage;
        hasEpisodesOfUser = true;
        return true;
    }

    /// <summary>Without what has no meaning in this training: Host refuses it, whatever its value is.</summary>
    private StartTrainingDto ToDto()
    {
        var meaning = Meaning;
        var amount = EnemyAmounts.ToDto(EnemyWay, EnemyValue);
        return new StartTrainingDto
        {
            Name = ownName,
            Learns = Mode.Learns,
            LearningsPerPhase = meaning.LearningsPerPhase is null ? null : LearningsPerPhase,
            BlockSharePercent = BlockSharePercent,
            ActorSpeed = ActorSpeed,
            VisionRadius = VisionRadius,
            Brain = meaning.Brain is null ? null : Brain.Brain,
            ModelId = meaning.Brain is null ? null : Brain.ModelId,
            Enemies = !HasEnemies ? amount.Way is null ? null : amount : amount with
            {
                Distance = EnemyDistance,
                Speed = EnemySpeed,
                VisionRadius = EnemyVisionRadius,
                Brain = meaning.EnemyBrain is null ? null : EnemyBrain.Brain,
                ModelId = meaning.EnemyBrain is null ? null : EnemyBrain.ModelId,
            },
            ExitReward = meaning.ExitReward is null ? null : ExitReward,
            CaughtPenalty = meaning.CaughtPenalty is null ? null : CaughtPenalty,
            Penalty = meaning.Penalty is null ? null : Penalty,
            WallPenalty = meaning.WallPenalty is null ? null : WallPenalty,
            EnemyRewards = meaning.EnemyRewards is null ? null : new EnemyRewardsDto
            {
                CatchReward = CatchReward,
                CatchBonus = CatchBonus,
                ExitPenalty = ExitPenalty,
                Penalty = EnemyPenalty,
                WallPenalty = EnemyWallPenalty,
            },
            ThresholdPercent = meaning.ThresholdPercent is null ? null : ThresholdPercent,
            Seed = Seed,
            Stages =
            [
                .. Stages.Select(stage => new StartTrainingStageDto
                {
                    Width = stage.Width,
                    Height = stage.Height,
                    Episodes = stage.Episodes,
                    MaxTurns = stage.MaxTurns,
                    WithEnemies = HasEnemies ? stage.WithEnemies : null,
                    EnemyCount = stage.WithEnemies
                        ? EnemyAmounts.ToDto(EnemyWay.FixedNumber, stage.TypedEnemyCount).Count
                        : null,
                }),
            ],
        };
    }

    /// <summary>Host refuses a common value of a setting that varies, and a radius that every variant has from its model.</summary>
    private StartTrainingDto WithoutVarying(StartTrainingDto training)
    {
        if (!Variants.IsOn)
        {
            return training;
        }

        var omitted = Variants.Rows.Select(row => row.Setting).ToList();
        if (PlaysOnlyWithModels(ActorSides.Hero))
        {
            omitted.Add(VaryingSettings.VisionRadius);
        }

        if (PlaysOnlyWithModels(ActorSides.Enemy))
        {
            omitted.Add(VaryingSettings.EnemyVisionRadius);
        }

        return omitted.Aggregate(training, (rest, setting) => VaryingField.Of(setting).Omit(rest));
    }

    private StartExperimentDto ToExperiment(StartTrainingDto training)
    {
        var trainings = Trainings;
        return new StartExperimentDto
        {
            Name = training.Name,
            Variants = Variants.Count,
            Training = WithoutVarying(training) with { Name = null },
            Settings =
            [
                .. Variants.Rows.Select(row => row.Field.IsBrain
                    ? new VaryingSettingDto
                    {
                        Setting = row.Setting,
                        Brains =
                        [
                            .. row.Cells.Select(cell => new VaryingBrainDto { Brain = cell.Brain!.Brain, ModelId = cell.Brain.ModelId }),
                        ],
                    }
                    : new VaryingSettingDto
                    {
                        Setting = row.Setting,
                        Numbers =
                        [
                            .. row.Cells.Select((cell, variant) => IsRadiusOfModel(row, trainings[variant]) ? null : cell.Number),
                        ],
                    }),
            ],
        };
    }

    /// <summary>The cell has the radius of the model that plays in this variant.</summary>
    internal bool IsRadiusOfModel(VaryingRow row, int variant) => IsRadiusOfModel(row, GetVariant(variant));

    private static bool IsRadiusOfModel(VaryingRow row, TrainingConditions training) => row.Field.IsVisionRadius
        && (row.Field.Side == ActorSides.Hero ? training.IsVisionRadiusFixed : training.IsEnemyVisionRadiusFixed);

    /// <summary>A field shows the errors of this path, which is that of a start of one training.</summary>
    private bool HasField(string path)
    {
        if (ExperimentPaths.FindStage(path) is var (index, field))
        {
            return index < stages.Count
                && (field is "width" or "height" or "episodes" or "maxTurns"
                    || (field == "enemyCount" && stages[index] is { WithEnemies: true, TypedEnemyCount: not null }));
        }

        return path is "learns" or "enemies.way"
            || (VaryingField.FindSetting(path) is { } setting
                && !Varies(setting)
                && (setting == VaryingSettings.EnemyValue || Meaning.VaryingSettings.Contains(setting))
                && !(VaryingField.Of(setting) is { IsVisionRadius: true, Side: { } side } && PlaysOnlyWithModels(side)));
    }

    /// <summary>The errors of a refused experiment that stand at no field.</summary>
    private IEnumerable<string> GetUnplacedErrors(ApiException failure)
    {
        foreach (var path in failure.FieldErrors.Keys)
        {
            var (row, hasCell) = ExperimentPaths.FindRow(path);
            var common = path.StartsWith(ExperimentPaths.Training, StringComparison.Ordinal)
                ? path[ExperimentPaths.Training.Length..]
                : null;
            if (path is "name" or "variants" || (hasCell && row < Variants.Rows.Count) || (common is not null && HasField(common)))
            {
                continue;
            }

            var place = row < Variants.Rows.Count ? SettingTexts.GetVaryingLabel(Variants.Rows[row.Value].Setting) : common ?? path;
            yield return $"{place}: {failure.GetFieldError(path)}";
        }
    }

    private async Task<StartedRun?> SendAsync(SentStart start)
    {
        sent = start;
        DropFailure();
        IsSending = true;
        try
        {
            if (start.Start is ExperimentStart experiment)
            {
                var startedExperiment = await commands.StartExperimentAsync(experiment);
                return new StartedRun(startedExperiment.Id, startedExperiment.Name, experiment.Experiment.Variants);
            }

            var started = await commands.StartTrainingAsync((TrainingStart)start.Start);
            return new StartedRun(started.Id, started.Name, Variants: null);
        }
        catch (ApiException exception)
        {
            Failure = exception;
            UnplacedErrors = start.Start is ExperimentStart ? [.. GetUnplacedErrors(exception)] : [];
            return null;
        }
        finally
        {
            IsSending = false;
        }
    }

    /// <summary>A start as it was sent, to find the place of an error of Host and to send it again.</summary>
    /// <param name="Start">With its key.</param>
    /// <param name="Training">The one training, or what the variants have in common.</param>
    /// <param name="Name">Of the training or the experiment.</param>
    /// <param name="Stages">The rows in their order: an error about a stage belongs to its row.</param>
    /// <param name="Rows">The same for the settings that vary, with their cells of then. Empty for one training.</param>
    /// <param name="Maps">Of every variant, see <see cref="GetMapsOfVariant"/>.</param>
    private sealed record SentStart(
        RepeatableStart Start,
        StartTrainingDto Training,
        string? Name,
        IReadOnlyList<TrainingStageFields> Stages,
        IReadOnlyList<(VaryingRow Row, IReadOnlyList<VaryingCell> Cells)> Rows,
        IReadOnlyList<string> Maps)
    {
        /// <summary>What stands before the field of a training in an error.</summary>
        public string Path => Start is ExperimentStart ? ExperimentPaths.Training : "";
    }
}
