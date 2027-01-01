using AiSandBox.Api.Dtos;
using AiSandBox.SharedKernel;
using AiSandBox.UI.Web.Api;
using AiSandBox.UI.Web.Features.EpisodeForms;
using AiSandBox.UI.Web.Shell;

namespace AiSandBox.UI.Web.Features.Training.Start;

/// <summary>A new training as its form has it, and its start. It begins with the defaults of Host.</summary>
public sealed class TrainingForm
{
    /// <summary>The number grows with the maps of the stages, but not as fast as their area.</summary>
    private const EnemyWay FirstEnemyWay = EnemyWay.Per10x10BySide;

    private readonly CommandSender commands;

    /// <summary>For the opponent and for all actors together: what holds in every episode.</summary>
    private readonly OptionsDto episodeOptions;

    private readonly List<TrainingStageFields> stages = [];

    /// <summary>
    /// The name that is sent: typed, or kept with <see cref="KeepsName"/>, also when it equals <see cref="NameOfHost"/>. Null: Host
    /// makes the name.
    /// </summary>
    private string? ownName;

    /// <summary>What the user has given, see <see cref="ThresholdPercent"/>.</summary>
    private int? ownThresholdPercent;

    private bool hasOwnThreshold;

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

    /// <summary>What the user has given. It is not lost while <see cref="VisionRadius"/> is that of the model.</summary>
    private int? ownVisionRadius;

    /// <inheritdoc cref="ownVisionRadius"/>
    private int? ownEnemyVisionRadius;

    /// <summary>Of the model in <see cref="Brain"/>.</summary>
    private int? modelVisionRadius;

    /// <summary>Of the model in <see cref="EnemyBrain"/>.</summary>
    private int? enemyModelVisionRadius;

    /// <summary>What was sent last, with its key.</summary>
    private TrainingStart? start;

    /// <summary>The rows of <see cref="start"/> in their order: an error of the server about a stage belongs to its row.</summary>
    private IReadOnlyList<TrainingStageFields> sentStages = [];

    /// <param name="options">The limits and defaults.</param>
    /// <param name="proposed">The stages for <see cref="GetFirstQuery"/>.</param>
    /// <param name="commands">Sends the start.</param>
    internal TrainingForm(OptionsDto options, IReadOnlyList<ProposedStageDto> proposed, CommandSender commands)
    {
        this.commands = commands;
        episodeOptions = options;
        Options = options.Training;
        HeroBrains = new SideBrains(ActorSides.Hero, options.Brains);
        EnemyBrains = new SideBrains(ActorSides.Enemy, options.Enemies.Brains);
        Mode = Options.Modes[0];
        LearningsPerPhase = GetFirst(defaults => defaults.LearningsPerPhase);
        BlockSharePercent = Options.BlockSharePercent.Default;
        ActorSpeed = Options.ActorSpeed.Default;
        ownVisionRadius = Options.VisionRadius.Default;
        EnemyValue = options.Enemies.Value.Default;
        EnemyDistance = options.Enemies.Distance.Default;
        EnemySpeed = options.Enemies.Speed.Default;
        ownEnemyVisionRadius = options.Enemies.VisionRadius.Default;

        // Also of the settings that have no meaning yet: they keep what the user gives when the mode is changed.
        Brain = new BrainChoice(GetFirst(defaults => defaults.Brain));
        EnemyBrain = new BrainChoice(GetFirst(defaults => defaults.EnemyBrain));
        ExitReward = GetFirst(defaults => defaults.ExitReward);
        CaughtPenalty = GetFirst(defaults => defaults.CaughtPenalty);
        Penalty = GetFirst(defaults => defaults.Penalty);
        WallPenalty = GetFirst(defaults => defaults.WallPenalty);
        CatchReward = GetFirst(defaults => defaults.EnemyRewards?.CatchReward);
        CatchBonus = GetFirst(defaults => defaults.EnemyRewards?.CatchBonus);
        ExitPenalty = GetFirst(defaults => defaults.EnemyRewards?.ExitPenalty);
        EnemyPenalty = GetFirst(defaults => defaults.EnemyRewards?.Penalty);
        EnemyWallPenalty = GetFirst(defaults => defaults.EnemyRewards?.WallPenalty);

        EpisodesPerStage = appliedEpisodes = Mode.Episodes;
        ProposalWidth = Options.ProposalWidth.Default;
        ProposalHeight = Options.ProposalHeight.Default;
        asked = GetQuery(ProposalWidth, ProposalHeight);
        SetStages(proposed);
    }

    internal TrainingOptionsDto Options { get; }

    internal EnemyOptionsDto EnemyOptions => episodeOptions.Enemies;

    internal SideBrains HeroBrains { get; }

    internal SideBrains EnemyBrains { get; }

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

    internal bool HeroLearns => Mode.Sides.Contains(ActorSides.Hero);

    internal bool EnemiesLearn => Mode.Sides.Contains(ActorSides.Enemy);

    /// <summary>Only when the sides learn in turns.</summary>
    internal int? LearningsPerPhase { get; set => Set(ref field, value); }

    internal int? BlockSharePercent { get; set => Set(ref field, value); }

    /// <summary>Of the hero, as are the radius and the brain below.</summary>
    internal int? ActorSpeed { get; set => Set(ref field, value); }

    /// <summary>That of the model while <see cref="IsVisionRadiusFixed"/>.</summary>
    internal int? VisionRadius
    {
        get => IsVisionRadiusFixed ? modelVisionRadius : ownVisionRadius;
        set => Set(ref ownVisionRadius, value);
    }

    /// <summary>Only when the hero does not learn, see <see cref="Choose"/>.</summary>
    internal BrainChoice Brain { get; private set; }

    /// <summary>What <see cref="EnemyValue"/> means, see <see cref="SetEnemyWay"/>.</summary>
    internal EnemyWay EnemyWay { get; private set; } = FirstEnemyWay;

    /// <summary>The number of enemies of every stage follows from it, see <see cref="SetEnemyValue"/>.</summary>
    internal decimal? EnemyValue { get; private set; }

    /// <summary>The other settings of the enemies have a meaning, and their fields are shown.</summary>
    internal bool HasEnemies => EnemyValue > 0;

    /// <summary>This mode is not possible without them.</summary>
    internal bool NeedsEnemies => Mode.WithoutEnemies is null;

    /// <summary>The smallest one to the hero at the start.</summary>
    internal int? EnemyDistance { get; set => Set(ref field, value); }

    internal int? EnemySpeed { get; set => Set(ref field, value); }

    /// <summary>That of the model while <see cref="IsEnemyVisionRadiusFixed"/>.</summary>
    internal int? EnemyVisionRadius
    {
        get => IsEnemyVisionRadiusFixed ? enemyModelVisionRadius : ownEnemyVisionRadius;
        set => Set(ref ownEnemyVisionRadius, value);
    }

    /// <summary>Only when the enemies do not learn, see <see cref="ChooseForEnemies"/>.</summary>
    internal BrainChoice EnemyBrain { get; private set; }

    /// <summary>A trained model plays only with the vision radius that it was trained with.</summary>
    internal bool IsVisionRadiusFixed => !HeroLearns && Brain.ModelId is not null;

    /// <inheritdoc cref="IsVisionRadiusFixed"/>
    internal bool IsEnemyVisionRadiusFixed => !EnemiesLearn && EnemyBrain.ModelId is not null;

    /// <summary>1 to 10 when the hero learns.</summary>
    internal LimitsDto VisionRadiusLimits => HeroLearns ? Options.VisionRadius : episodeOptions.VisionRadius;

    internal LimitsDto EnemyVisionRadiusLimits => EnemiesLearn ? Options.VisionRadius : EnemyOptions.VisionRadius;

    /// <summary>For the hero, as the three below.</summary>
    internal decimal? ExitReward { get; set => Set(ref field, value); }

    internal decimal? CaughtPenalty { get; set => Set(ref field, value); }

    internal decimal? Penalty { get; set => Set(ref field, value); }

    /// <summary>For every single hit into a wall.</summary>
    internal decimal? WallPenalty { get; set => Set(ref field, value); }

    /// <summary>For the enemies, as the four below.</summary>
    internal decimal? CatchReward { get; set => Set(ref field, value); }

    internal decimal? CatchBonus { get; set => Set(ref field, value); }

    internal decimal? ExitPenalty { get; set => Set(ref field, value); }

    internal decimal? EnemyPenalty { get; set => Set(ref field, value); }

    /// <inheritdoc cref="WallPenalty"/>
    internal decimal? EnemyWallPenalty { get; set => Set(ref field, value); }

    /// <summary>
    /// What has a meaning in this training: a setting whose default is null has none, so its field is not shown and it is not sent.
    /// </summary>
    internal TrainingDefaultsDto Meaning => HasEnemies ? Mode.WithEnemies : Mode.WithoutEnemies ?? Mode.WithEnemies;

    /// <summary>
    /// The default follows the settings until the user gives a threshold, also one that equals the default (see
    /// <see cref="KeepThreshold"/>).
    /// </summary>
    internal int? ThresholdPercent
    {
        get => hasOwnThreshold ? ownThresholdPercent : Meaning.ThresholdPercent;
        set
        {
            if (value != ThresholdPercent)
            {
                FollowWithName();
            }

            (ownThresholdPercent, hasOwnThreshold) = (value, true);
        }
    }

    /// <summary>The number for all stages. They get it with <see cref="ApplyEpisodesPerStage"/>.</summary>
    internal int? EpisodesPerStage { get; set; }

    /// <summary>Null: Host draws it.</summary>
    internal long? Seed { get; set => Set(ref field, value); }

    /// <summary>In the order in which they will be sent.</summary>
    internal IReadOnlyList<TrainingStageFields> Stages => stages;

    /// <summary>The stages have the mark <em>With enemies</em>. Otherwise all have the enemies, or there are none.</summary>
    internal bool HasMarks => HasEnemies && Mode.CanHaveStagesWithoutEnemies;

    /// <summary>What marks a stage without enemies in a training with them. It does not count for the early end.</summary>
    internal int? ThresholdWithoutEnemies => HasMarks ? Options.ThresholdPercentWithoutEnemies : null;

    /// <summary>
    /// Only for <see cref="ProposeAsync"/>, as is the height. Not sent with the training, and never an obstacle for its start.
    /// </summary>
    internal int? ProposalWidth { get; set; }

    internal int? ProposalHeight { get; set; }

    internal bool CanAddStage => !IsLocked && stages.Count < Options.Stages.Max;

    internal bool CanRemoveStage => !IsLocked && stages.Count > Options.Stages.Min;

    internal bool CanPropose => !IsLocked && IsValid(GetQuery(ProposalWidth, ProposalHeight));

    /// <summary>
    /// The rows are still those of the last proposal, but the settings give others now. With enemies who learns, their number, their
    /// distance, both speeds and the block share count. Without enemies nothing does: another speed never changes a row (spec 0015).
    /// Not with more enemies than the map has room for either: a field says so, and Host would refuse it.
    /// </summary>
    internal bool NeedsProposal
    {
        get
        {
            var query = GetQuery(asked.Width, asked.Height);
            return !IsLocked && query != asked && (HasEnemies || AsksForEnemies(asked)) && IsValid(query)
                && !(GetEnemyCount(query.Width, query.Height) > GetEnemyRoom(query.Width!.Value, query.Height!.Value).Limit)
                && !AreStagesChanged();
        }
    }

    /// <summary>Without the number of the training, which is not known before the start.</summary>
    internal string NameOfHost
    {
        get
        {
            var size = GetLargest(stages) is { } stage ? $"{TrainingTexts.GetSize(stage.Width, stage.Height)} " : "";
            var (learner, enemies) = HasEnemies
                ? (Mode.Sides.Count > 1 ? "both " : HeroLearns ? "hero " : "enemies ",
                    $" e{new EnemyAmount(EnemyWay, EnemyValue!.Value).ToShortText()}"
                        + (stages.Any(stage => stage is { WithEnemies: true, TypedEnemyCount: not null }) ? "m" : ""))
                : ("", "");
            var (radius, speed) = HeroLearns ? (VisionRadius, ActorSpeed) : (EnemyVisionRadius, EnemySpeed);
            return $"PPO {learner}{size}b{BlockSharePercent} r{radius} s{speed}{enemies}";
        }
    }

    /// <summary>The sum of the rewards of the hero in an episode that finds the exit after half of its steps, without hits into a wall.</summary>
    internal decimal? HalfwayReward =>
        GetExitRewardError(ExitReward) is null && GetPenaltyError(Penalty) is null ? ExitReward + (Penalty / 2) : null;

    /// <summary>The same of an enemy when the hero is caught after half of the steps, without the bonus.</summary>
    internal decimal? HalfwayCatchReward =>
        GetCatchRewardError(CatchReward) is null && GetEnemyPenaltyError(EnemyPenalty) is null
            ? CatchReward + (EnemyPenalty / 2)
            : null;

    internal bool IsSending { get; private set; }

    /// <summary>Why the last start was refused or is not confirmed.</summary>
    internal ApiException? Failure { get; private set; }

    /// <summary>It is not known whether a training was created. Only the same start can be sent again.</summary>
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
        ProposalFailure is { } failure && GetQuery(asked.Width, asked.Height) == asked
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

    /// <summary>A mode that needs enemies gets one when there is none.</summary>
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
            EnemyValue = 1;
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

    internal void SetEnemyValue(decimal? value)
    {
        if (value != EnemyValue)
        {
            EnemyValue = value;
            FollowWithName();
        }
    }

    /// <summary>On a map of this size, see <see cref="EnemyAmounts.GetCount"/>.</summary>
    internal int? GetEnemyCount(int? width, int? height) =>
        EnemyAmounts.GetCount(EnemyOptions, EnemyWay, EnemyValue, width, height);

    /// <summary>On a map of this size, which is within its limits.</summary>
    internal EnemyRoom GetEnemyRoom(int width, int height) =>
        new(width, height, EnemyOptions.Distance, EnemyDistance, Options.BlockSharePercent, BlockSharePercent);

    /// <summary>The user has typed in the field of the threshold, perhaps the number that stands there already.</summary>
    internal void KeepThreshold() => (ownThresholdPercent, hasOwnThreshold) = (ThresholdPercent, true);

    /// <summary>
    /// The user has changed a setting or a stage: a typed name counts only when typing it was the last change. Not called for
    /// stages that follow the settings by themselves. An automatic proposal that is being read is outdated by it.
    /// </summary>
    internal void FollowWithName()
    {
        version++;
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
        Brain = choice;
        FollowWithName();
        if (choice.ModelId is null)
        {
            ownVisionRadius = shown;
        }
        else
        {
            modelVisionRadius = models.Find(choice.ModelId, ActorSides.Hero)?.VisionRadius ?? shown;
        }
    }

    /// <summary><see cref="Choose"/> for the enemies.</summary>
    internal void ChooseForEnemies(BrainChoice choice, ModelList models)
    {
        if (choice == EnemyBrain)
        {
            return;
        }

        var shown = EnemyVisionRadius;
        EnemyBrain = choice;
        FollowWithName();
        if (choice.ModelId is null)
        {
            ownEnemyVisionRadius = shown;
        }
        else
        {
            enemyModelVisionRadius = models.Find(choice.ModelId, ActorSides.Enemy)?.VisionRadius ?? shown;
        }
    }

    /// <summary>Steps in a turn of an actor of this side. Null while the field is not valid.</summary>
    internal int? GetSpeed(string side) => ValidSpeed(side == ActorSides.Hero ? ActorSpeed : EnemySpeed);

    /// <summary>For the steps of a whole episode of a side that learns. Null while the field is not valid.</summary>
    internal decimal? GetPenaltyOfSteps(string side) => side == ActorSides.Hero
        ? GetPenaltyError(Penalty) is null ? Penalty : null
        : GetEnemyPenaltyError(EnemyPenalty) is null ? EnemyPenalty : null;

    /// <summary>
    /// The most that an actor of a side can lose by hits into a wall in one episode, in words: every step of the longest episode of
    /// all stages is a hit. Null without a price, and while a field that it depends on is not valid.
    /// </summary>
    internal string? GetHighestWallCost(string side)
    {
        var (price, error) = side == ActorSides.Hero
            ? (WallPenalty, GetWallPenaltyError(WallPenalty))
            : (EnemyWallPenalty, GetEnemyWallPenaltyError(EnemyWallPenalty));
        return error is null && price is { } value and not 0
            && GetSpeed(side) is { } speed
            && stages.TrueForAll(stage => stage.GetLongestEpisode(side) is not null)
            && stages.Max(stage => stage.MaxTurns) is { } turns
            ? TrainingTexts.GetHighestWallCost(value, turns, speed)
            : null;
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
            Brain = training.ModelDeleted ? new BrainChoice(Brain: null) : new BrainChoice(training.Brain, training.ModelId);
        }

        if (training.ModelDeleted)
        {
            remarks.Add(EpisodeValues.GetRemarkOfDeleted(ActorSides.Hero, training.ModelName));
        }

        if (IsVisionRadiusFixed)
        {
            modelVisionRadius = training.VisionRadius;
        }
        else
        {
            ownVisionRadius = training.VisionRadius;
        }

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
        asked = GetQuery(ProposalWidth, ProposalHeight);
        return remarks;
    }

    /// <summary>Sends the fields as a new start.</summary>
    /// <returns>Null when it failed, see <see cref="Failure"/>.</returns>
    internal Task<TrainingStartedDto?> StartAsync()
    {
        sentStages = [.. stages];
        return SendAsync(new TrainingStart(ToDto()));
    }

    /// <summary>Sends exactly the same start with the same key again.</summary>
    /// <inheritdoc cref="StartAsync"/>
    internal Task<TrainingStartedDto?> TryAgainAsync() => SendAsync(start!);

    /// <summary>The refused values can be sent again, and a start that is not confirmed is given up.</summary>
    internal void DropFailure() => Failure = null;

    /// <summary>
    /// Replaces all stages by those that Host proposes. The form is locked until the answer is there. When it fails, the stages
    /// stay as they are, see <see cref="ProposalFailure"/>.
    /// </summary>
    /// <param name="read">Asks Host.</param>
    internal Task ProposeAsync(Func<ProposedStagesQueryDto, Task<IReadOnlyList<ProposedStageDto>>> read) =>
        CanPropose ? ProposeAsync(GetQuery(ProposalWidth, ProposalHeight), read) : Task.CompletedTask;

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
                await ProposeAsync(GetQuery(asked.Width, asked.Height), read);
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
        return value is not null && (value.Length > Options.MaxNameLength || value.Trim() != value)
            ? $"Must be at most {Options.MaxNameLength} characters without spaces at its ends."
            : Failure is { Code: ErrorCodes.TrainingNameTaken } && value == start!.Training.Name
                ? ErrorTexts.Get(ErrorCodes.TrainingNameTaken)
                : GetRefusal("name", sent => sent.Name, value);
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

    /// <summary>Of the value and of the numbers that it gives in the stages that have no typed one.</summary>
    internal string? GetEnemyValueError(decimal? value)
    {
        if (EnemyAmounts.GetError(EnemyOptions, EnemyWay, value, NeedsEnemies) is { } error)
        {
            return error;
        }

        var amount = new EnemyAmount(EnemyWay, value!.Value);
        // What is possible in the stage with the smallest possible value is possible in every stage.
        var (index, room) = IsDistanceTooLarge
            ? default
            : stages.Index()
                .Where(row => row.Item is { WithEnemies: true, TypedEnemyCount: null })
                .Select(row => (row.Index, Room: row.Item.EnemyRoom))
                .Where(row => row.Room is not null)
                .OrderBy(row => row.Room!.GetLargestValue(amount))
                .FirstOrDefault();
        return room?.GetError(amount, $"in stage {index + 1}")
            ?? GetRefusal(
                EnemyAmounts.GetField(EnemyWay),
                sent => (EnemyAmounts.Get(sent.Enemies), GetMaps(sent)),
                (amount, GetMaps(ToDto())));
    }

    /// <summary>
    /// For a value within its limits. Every stage with enemies has to be wider. It is the first error of the enemies: as long as it is
    /// there, nothing is said about their number.
    /// </summary>
    internal string? GetEnemyDistanceError(int? distance) =>
        GetErrorOfWidths(distance) ?? GetRefusal("enemies.distance", sent => sent.Enemies?.Distance, distance);

    /// <summary>Of a typed number. The calculated one is a question of the value.</summary>
    internal string? GetEnemyCountError(TrainingStageFields stage, decimal? typed) =>
        EnemyAmounts.GetError(EnemyOptions, EnemyWay.FixedNumber, typed, needsEnemies: true)
            ?? (IsDistanceTooLarge ? null : stage.EnemyRoom?.GetErrorOfTyped((int)typed!.Value))
            ?? GetStageRefusal(
                stage,
                "enemyCount",
                (training, sent) =>
                    ((decimal?)sent.EnemyCount, sent.Width, sent.Height, training.BlockSharePercent, training.Enemies?.Distance),
                (typed, stage.Width, stage.Height, BlockSharePercent, EnemyDistance));

    internal string? GetExitRewardError(decimal? value) =>
        GetRewardError(Options.ExitReward, value) ?? GetRefusal("exitReward", sent => sent.ExitReward, value);

    internal string? GetCaughtPenaltyError(decimal? value) =>
        GetRewardError(Options.Penalty, value) ?? GetRefusal("caughtPenalty", sent => sent.CaughtPenalty, value);

    internal string? GetPenaltyError(decimal? value) =>
        GetRewardError(Options.Penalty, value) ?? GetRefusal("penalty", sent => sent.Penalty, value);

    internal string? GetWallPenaltyError(decimal? value) => GetErrorOfWallPenalty(value)
        ?? GetRefusal("wallPenalty", sent => sent.WallPenalty, value);

    internal string? GetCatchRewardError(decimal? value) => GetRewardError(Options.ExitReward, value)
        ?? GetRefusal("enemyRewards.catchReward", sent => sent.EnemyRewards?.CatchReward, value);

    internal string? GetCatchBonusError(decimal? value) => GetRewardError(Options.CatchBonus, value)
        ?? GetRefusal("enemyRewards.catchBonus", sent => sent.EnemyRewards?.CatchBonus, value);

    internal string? GetExitPenaltyError(decimal? value) => GetRewardError(Options.Penalty, value)
        ?? GetRefusal("enemyRewards.exitPenalty", sent => sent.EnemyRewards?.ExitPenalty, value);

    internal string? GetEnemyPenaltyError(decimal? value) => GetRewardError(Options.Penalty, value)
        ?? GetRefusal("enemyRewards.penalty", sent => sent.EnemyRewards?.Penalty, value);

    internal string? GetEnemyWallPenaltyError(decimal? value) => GetErrorOfWallPenalty(value)
        ?? GetRefusal("enemyRewards.wallPenalty", sent => sent.EnemyRewards?.WallPenalty, value);

    /// <summary>For a value within its limits.</summary>
    internal string? GetTurnsError(TrainingStageFields stage, int? turns)
    {
        if (turns * Mode.Sides.Max(GetSpeed) > Options.MaxEpisodeSteps)
        {
            return $"Turns x speed must be at most {Format.Count(Options.MaxEpisodeSteps)}.";
        }

        // Too many enemies are an error of their own, and so is a distance that leaves no room for them.
        var enemies = IsDistanceTooLarge || stage.EnemyCount > (stage.EnemyRoom?.Limit ?? EnemyAmount.MaxCount)
            ? null
            : (long?)stage.EnemyCount;
        var stepsPerTurn = ActorSpeed + (stage.WithEnemies ? enemies * EnemySpeed : 0);
        return turns * stepsPerTurn > episodeOptions.MaxEpisodeSteps
            ? EpisodeForm.GetErrorOfAllSteps(episodeOptions.MaxEpisodeSteps, stepsPerTurn!.Value)
            : GetStageRefusal(stage, "maxTurns", sent => sent.MaxTurns, turns);
    }

    /// <summary>What is wrong with the marks of all stages together. Null: nothing.</summary>
    internal string? GetMarksError() =>
        HasMarks && !stages.Any(stage => stage.WithEnemies) ? "At least one stage must have enemies." : null;

    /// <summary>What the server said about a value of a stage, wherever its row is now.</summary>
    internal string? GetStageRefusal<T>(
        TrainingStageFields stage, string field, Func<StartTrainingStageDto, T> getSent, T value) =>
        GetStageRefusal(stage, field, (_, sent) => getSent(sent), value);

    /// <inheritdoc cref="Refusal.GetError"/>
    internal string? GetRefusal<T>(string field, Func<StartTrainingDto, T> getSent, T value) =>
        Failure is null ? null : new Refusal(start!.Training, Failure).GetError(field, getSent, value);

    /// <summary>The distance is valid, but not in the narrowest stage with enemies.</summary>
    private bool IsDistanceTooLarge => GetErrorOfWidths(EnemyDistance) is not null;

    private string? GetErrorOfWidths(int? distance)
    {
        var (index, stage) = stages.Index()
            .Where(row => row.Item.WithEnemies && TrainingStageFields.IsWithin(Options.Width, row.Item.Width))
            .OrderBy(row => row.Item.Width)
            .FirstOrDefault();
        return stage is not null && distance >= stage.Width
            ? $"Is {distance}, but must be smaller than the width of every stage with enemies, and stage {index + 1} has {stage.Width}: "
                + "set a smaller distance, a wider stage, or a stage without enemies."
            : null;
    }

    /// <summary>Everything that the numbers of the enemies depend on, except the setting itself. To compare two starts.</summary>
    private static string GetMaps(StartTrainingDto training)
    {
        var stages = training.Stages!.Select(stage => $"{stage!.Width}x{stage.Height} {stage.WithEnemies} {stage.EnemyCount}");
        return $"{training.BlockSharePercent} {training.Enemies?.Distance}: {string.Join(", ", stages)}";
    }

    private string? GetStageRefusal<T>(
        TrainingStageFields stage, string field, Func<StartTrainingDto, StartTrainingStageDto, T> getSent, T value)
    {
        for (var index = 0; index < sentStages.Count; index++)
        {
            if (sentStages[index] == stage)
            {
                return GetRefusal($"stages[{index}].{field}", sent => getSent(sent, sent.Stages![index]!), value);
            }
        }

        // It was added after the start.
        return null;
    }

    private void FillWith(EnemiesDto enemies, List<string> remarks)
    {
        EnemyWay = EnemyAmounts.GetWay(enemies.Way);
        EnemyValue = enemies.Value ?? enemies.Count;
        EnemyDistance = enemies.Distance;
        EnemySpeed = enemies.Speed;
        if (enemies.Brain is not null)
        {
            EnemyBrain = enemies.ModelDeleted ? new BrainChoice(Brain: null) : new BrainChoice(enemies.Brain, enemies.ModelId);
        }

        if (enemies.ModelDeleted)
        {
            remarks.Add(EpisodeValues.GetRemarkOfDeleted(ActorSides.Enemy, enemies.ModelName));
        }

        if (IsEnemyVisionRadiusFixed)
        {
            enemyModelVisionRadius = enemies.VisionRadius;
        }
        else
        {
            ownEnemyVisionRadius = enemies.VisionRadius;
        }
    }

    /// <summary>The user changes a setting.</summary>
    private void Set<T>(ref T field, T value)
    {
        if (!EqualityComparer<T>.Default.Equals(field, value))
        {
            field = value;
            FollowWithName();
        }
    }

    /// <summary>The first default of a setting that not every training has.</summary>
    private T? GetFirst<T>(Func<TrainingDefaultsDto, T?> get) => Options.Modes
        .SelectMany(mode => new[] { mode.WithoutEnemies, mode.WithEnemies })
        .OfType<TrainingDefaultsDto>()
        .Select(get)
        .FirstOrDefault(value => value is not null);

    private int? ValidSpeed(int? value) => TrainingStageFields.IsWithin(Options.ActorSpeed, value) ? value : null;

    /// <summary>With all settings that count for the stages.</summary>
    private ProposedStagesQueryDto GetQuery(int? width, int? height)
    {
        var amount = EnemyAmounts.ToDto(EnemyWay, EnemyValue);
        return new ProposedStagesQueryDto
        {
            Width = width,
            Height = height,
            ActorSpeed = ActorSpeed,
            Learns = Mode.Learns,
            EnemyWay = amount.Way,
            EnemyCount = amount.Count,
            EnemyValue = amount.Value,
            EnemySpeed = EnemySpeed,
            EnemyDistance = EnemyDistance,
            BlockSharePercent = BlockSharePercent,
        };
    }

    /// <summary>
    /// All values are within their own limits. What they have to do with each other is a question for Host, which says what is wrong.
    /// </summary>
    private bool IsValid(ProposedStagesQueryDto query) =>
        LimitTexts.GetErrorOfRequired(Options.ProposalWidth, query.Width) is null
        && LimitTexts.GetErrorOfRequired(Options.ProposalHeight, query.Height) is null
        && LimitTexts.GetErrorOfRequired(Options.ActorSpeed, query.ActorSpeed) is null
        && EnemyAmounts.GetError(EnemyOptions, EnemyWay, EnemyValue, NeedsEnemies) is null
        && (!HasEnemies
            || (LimitTexts.GetErrorOfRequired(EnemyOptions.Speed, query.EnemySpeed) is null
                && LimitTexts.GetErrorOfRequired(EnemyOptions.Distance, query.EnemyDistance) is null
                && LimitTexts.GetErrorOfRequired(Options.BlockSharePercent, query.BlockSharePercent) is null));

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

    private string? GetRewardError(DecimalLimitsDto limits, decimal? value) =>
        LimitTexts.GetErrorOfRequired(limits, value) ?? LimitTexts.GetErrorOfDecimals(Options.RewardDecimals, value);

    private string? GetErrorOfWallPenalty(decimal? value) => LimitTexts.GetErrorOfRequired(Options.WallPenalty, value)
        ?? LimitTexts.GetErrorOfDecimals(Options.WallPenaltyDecimals, value);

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

    private async Task<TrainingStartedDto?> SendAsync(TrainingStart sent)
    {
        start = sent;
        Failure = null;
        IsSending = true;
        try
        {
            return await commands.StartTrainingAsync(sent);
        }
        catch (ApiException exception)
        {
            Failure = exception;
            return null;
        }
        finally
        {
            IsSending = false;
        }
    }
}
