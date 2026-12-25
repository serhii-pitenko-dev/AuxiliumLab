using AiSandBox.Api.Dtos;
using AiSandBox.SharedKernel;
using AiSandBox.UI.Web.Api;
using AiSandBox.UI.Web.Shell;

namespace AiSandBox.UI.Web.Features.Training.Start;

/// <summary>A new training as its form has it, and its start. It begins with the defaults of Host.</summary>
public sealed class TrainingForm
{
    private readonly CommandSender commands;

    private readonly List<TrainingStageFields> stages = [];

    /// <summary>The name that the user has given, null while it is <see cref="NameOfHost"/>.</summary>
    private string? ownName;

    /// <summary>The value of <see cref="EpisodesPerStage"/> that the stages have got last.</summary>
    private int? appliedEpisodes;

    /// <summary>The stages have got a number of the user. It stays true, also when the first number comes back.</summary>
    private bool hasEpisodesOfUser;

    /// <summary>What was sent last, with its key.</summary>
    private TrainingStart? start;

    /// <summary>The rows of <see cref="start"/> in their order: an error of the server about a stage belongs to its row.</summary>
    private IReadOnlyList<TrainingStageFields> sentStages = [];

    /// <param name="options">The limits and defaults.</param>
    /// <param name="proposed">The stages for the default size.</param>
    /// <param name="commands">Sends the start.</param>
    internal TrainingForm(
        TrainingOptionsDto options, IReadOnlyList<ProposedStageDto> proposed, CommandSender commands)
    {
        this.commands = commands;
        Options = options;
        BlockSharePercent = options.BlockSharePercent.Default;
        ActorSpeed = options.ActorSpeed.Default;
        VisionRadius = options.VisionRadius.Default;
        ExitReward = options.ExitReward.Default;
        Penalty = options.Penalty.Default;
        ThresholdPercent = options.ThresholdPercent.Default;
        EpisodesPerStage = appliedEpisodes = options.Episodes.Default;
        ProposalWidth = options.Width.Default;
        ProposalHeight = options.Height.Default;
        SetStages(proposed);
    }

    internal TrainingOptionsDto Options { get; }

    /// <summary>
    /// Follows the settings as <see cref="NameOfHost"/> until the user changes it, and again after it was emptied or typed
    /// back. A name of the user stays one when the settings give the same text later.
    /// </summary>
    internal string? Name
    {
        get => ownName ?? NameOfHost;
        set => ownName = string.IsNullOrEmpty(value) || value == NameOfHost ? null : value;
    }

    /// <summary>Host makes the name, and adds the number of the training to it.</summary>
    internal bool HasNameOfHost => ownName is null;

    internal int? BlockSharePercent { get; set; }

    internal int? ActorSpeed { get; set; }

    internal int? VisionRadius { get; set; }

    internal decimal? ExitReward { get; set; }

    internal decimal? Penalty { get; set; }

    internal int? ThresholdPercent { get; set; }

    /// <summary>The number for all stages. They get it with <see cref="ApplyEpisodesPerStage"/>.</summary>
    internal int? EpisodesPerStage { get; set; }

    /// <summary>Null: Host draws it.</summary>
    internal long? Seed { get; set; }

    /// <summary>In the order in which they will be sent.</summary>
    internal IReadOnlyList<TrainingStageFields> Stages => stages;

    /// <summary>
    /// Only for <see cref="ProposeAsync"/>, as is the height. Not sent with the training, and never an obstacle for its start.
    /// </summary>
    internal int? ProposalWidth { get; set; }

    internal int? ProposalHeight { get; set; }

    internal bool CanAddStage => !IsLocked && stages.Count < Options.Stages.Max;

    internal bool CanRemoveStage => !IsLocked && stages.Count > Options.Stages.Min;

    internal bool CanPropose =>
        !IsLocked
        && LimitTexts.GetErrorOfRequired(Options.Width, ProposalWidth) is null
        && LimitTexts.GetErrorOfRequired(Options.Height, ProposalHeight) is null
        && LimitTexts.GetErrorOfRequired(Options.ActorSpeed, ActorSpeed) is null;

    /// <summary>Without the number of the training, which is not known before the start.</summary>
    internal string NameOfHost
    {
        get
        {
            var size = GetLargestStage() is { } stage ? $"{TrainingTexts.GetSize(stage.Width, stage.Height)} " : "";
            return $"PPO {size}b{BlockSharePercent} r{VisionRadius}";
        }
    }

    /// <summary>The sum of the rewards of an episode that finds the exit after half of its steps.</summary>
    internal decimal? HalfwayReward =>
        GetExitRewardError(ExitReward) is null && GetPenaltyError(Penalty) is null ? ExitReward + (Penalty / 2) : null;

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

    /// <summary>Nothing can be changed or sent.</summary>
    internal bool IsLocked => HasOpenStart || IsProposing;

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
    /// <param name="read">Gets the width, the height and the speed.</param>
    internal async Task ProposeAsync(Func<int, int, int, Task<IReadOnlyList<ProposedStageDto>>> read)
    {
        if (!CanPropose)
        {
            return;
        }

        ProposalFailure = null;
        IsProposing = true;
        try
        {
            SetStages(await read(ProposalWidth!.Value, ProposalHeight!.Value, ActorSpeed!.Value));
        }
        catch (ApiException exception)
        {
            ProposalFailure = exception;
        }
        finally
        {
            IsProposing = false;
        }
    }

    /// <summary>Puts a copy of the stage under it.</summary>
    internal void AddBelow(TrainingStageFields stage)
    {
        if (CanAddStage)
        {
            stages.Insert(stages.IndexOf(stage) + 1, new TrainingStageFields(stage));
        }
    }

    internal void Remove(TrainingStageFields stage)
    {
        if (CanRemoveStage)
        {
            stages.Remove(stage);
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
        // As it is sent: the name of Host is not.
        var value = name == Name ? ownName : string.IsNullOrEmpty(name) ? null : name;
        return value is not null && (value.Length > Options.MaxNameLength || value.Trim() != value)
            ? $"Must be at most {Options.MaxNameLength} characters without spaces at its ends."
            : Failure is { Code: ErrorCodes.TrainingNameTaken } && value == start!.Training.Name
                ? ErrorTexts.Get(ErrorCodes.TrainingNameTaken)
                : GetRefusal("name", sent => sent.Name, value);
    }

    internal string? GetExitRewardError(decimal? value) =>
        GetRewardError(Options.ExitReward, value) ?? GetRefusal("exitReward", sent => sent.ExitReward, value);

    internal string? GetPenaltyError(decimal? value) =>
        GetRewardError(Options.Penalty, value) ?? GetRefusal("penalty", sent => sent.Penalty, value);

    /// <summary>For a value within its limits.</summary>
    internal string? GetTurnsError(TrainingStageFields stage, int? turns) =>
        turns * ActorSpeed > Options.MaxEpisodeSteps
            ? $"Turns x speed must be at most {Format.Count(Options.MaxEpisodeSteps)}."
            : GetStageRefusal(stage, "maxTurns", sent => sent.MaxTurns, turns);

    /// <summary>What the server said about a value of a stage, wherever its row is now.</summary>
    internal string? GetStageRefusal(
        TrainingStageFields stage, string field, Func<StartTrainingStageDto, int?> getSent, int? value)
    {
        for (var index = 0; index < sentStages.Count; index++)
        {
            if (sentStages[index] == stage)
            {
                return GetRefusal($"stages[{index}].{field}", sent => getSent(sent.Stages![index]!), value);
            }
        }

        // It was added after the start.
        return null;
    }

    /// <inheritdoc cref="Refusal.GetError"/>
    internal string? GetRefusal<T>(string field, Func<StartTrainingDto, T> getSent, T value) =>
        Failure is null ? null : new Refusal(start!.Training, Failure).GetError(field, getSent, value);

    /// <summary>The first of those with the most cells, null when no stage has a valid size.</summary>
    private TrainingStageFields? GetLargestStage() =>
        stages.Where(stage => stage.Cells is not null).OrderByDescending(stage => stage.Cells).FirstOrDefault();

    private void SetStages(IReadOnlyList<ProposedStageDto> proposed)
    {
        // Also a number in the field that the stages have not got yet.
        TakeEpisodesPerStage();
        stages.Clear();
        foreach (var stage in proposed)
        {
            var row = new TrainingStageFields(this, stage);
            if (hasEpisodesOfUser)
            {
                row.Episodes = appliedEpisodes;
            }

            stages.Add(row);
        }
    }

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

    private StartTrainingDto ToDto() => new()
    {
        Name = ownName,
        BlockSharePercent = BlockSharePercent,
        ActorSpeed = ActorSpeed,
        VisionRadius = VisionRadius,
        ExitReward = ExitReward,
        Penalty = Penalty,
        ThresholdPercent = ThresholdPercent,
        Seed = Seed,
        Stages =
        [
            .. Stages.Select(stage => new StartTrainingStageDto
            {
                Width = stage.Width,
                Height = stage.Height,
                Episodes = stage.Episodes,
                MaxTurns = stage.MaxTurns,
            }),
        ],
    };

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
