using AiSandBox.Api.Dtos;
using AiSandBox.SharedKernel;
using AiSandBox.UI.Web.Api;
using AiSandBox.UI.Web.Shell;

namespace AiSandBox.UI.Web.Features.Training.Start;

/// <summary>A new training as its form has it, and its start. It begins with the defaults of Host.</summary>
public sealed class TrainingForm
{
    private readonly CommandSender commands;

    /// <summary>For every possible side, so that a stage that goes and comes back keeps its numbers.</summary>
    private readonly IReadOnlyList<TrainingStageFields> allStages;

    /// <summary>What was sent last, with its key.</summary>
    private TrainingStart? start;

    internal TrainingForm(TrainingOptionsDto options, CommandSender commands)
    {
        this.commands = commands;
        Options = options;
        LargestMap = options.LargestMap.Default ?? options.LargestMap.Min;
        BlockSharePercent = options.BlockSharePercent.Default;
        ActorSpeed = options.ActorSpeed.Default;
        VisionRadius = options.VisionRadius.Default;
        ExitReward = options.ExitReward.Default;
        Penalty = options.Penalty.Default;
        ThresholdPercent = options.ThresholdPercent.Default;
        allStages =
        [
            .. Enumerable.Range(1, options.LargestMap.Max / options.SideStep)
                .Select(number => new TrainingStageFields(this, number * options.SideStep)),
        ];
    }

    internal TrainingOptionsDto Options { get; }

    /// <summary>Empty: Host makes it, see <see cref="NameOfHost"/>.</summary>
    internal string? Name { get; set; }

    internal int LargestMap { get; set; }

    internal int? BlockSharePercent { get; set; }

    internal int? ActorSpeed { get; set; }

    internal int? VisionRadius { get; set; }

    internal decimal? ExitReward { get; set; }

    internal decimal? Penalty { get; set; }

    internal int? ThresholdPercent { get; set; }

    /// <summary>Null: Host draws it.</summary>
    internal long? Seed { get; set; }

    internal IEnumerable<int> Sides =>
        allStages.Select(stage => stage.Side).Where(side => side >= Options.LargestMap.Min);

    /// <summary>One for every map up to the largest one.</summary>
    internal IReadOnlyList<TrainingStageFields> Stages => [.. allStages.Where(stage => stage.Side <= LargestMap)];

    /// <summary>Without the number of the training, which is not known before the start.</summary>
    internal string NameOfHost => $"PPO {LargestMap}x{LargestMap} b{BlockSharePercent} r{VisionRadius}";

    /// <summary>The sum of the rewards of an episode that finds the exit after half of its steps.</summary>
    internal decimal? HalfwayReward =>
        GetExitRewardError(ExitReward) is null && GetPenaltyError(Penalty) is null ? ExitReward + (Penalty / 2) : null;

    internal bool IsSending { get; private set; }

    /// <summary>Why the last start was refused or is not confirmed.</summary>
    internal ApiException? Failure { get; private set; }

    /// <summary>It is not known whether a training was created. Only the same start can be sent again.</summary>
    internal bool IsNotConfirmed => Failure is { IsUnconfirmed: true };

    internal bool IsLocked => IsSending || IsNotConfirmed;

    /// <summary>Sends the fields as a new start.</summary>
    /// <returns>Null when it failed, see <see cref="Failure"/>.</returns>
    internal Task<TrainingStartedDto?> StartAsync() => SendAsync(new TrainingStart(ToDto()));

    /// <summary>Sends exactly the same start with the same key again.</summary>
    /// <inheritdoc cref="StartAsync"/>
    internal Task<TrainingStartedDto?> TryAgainAsync() => SendAsync(start!);

    /// <summary>The refused values can be sent again, and a start that is not confirmed is given up.</summary>
    internal void DropFailure() => Failure = null;

    internal string? GetNameError(string? name)
    {
        var value = Normalize(name);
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

    /// <summary>What the server said about a value of a stage.</summary>
    internal string? GetStageRefusal(
        TrainingStageFields stage, string field, Func<StartTrainingStageDto, int?> getSent, int? value)
    {
        var index = (stage.Side / Options.SideStep) - 1;
        return GetRefusal(
            $"stages[{index}].{field}", sent => sent.Stages!.ElementAtOrDefault(index) is { } row ? getSent(row) : null, value);
    }

    /// <inheritdoc cref="Refusal.GetError"/>
    internal string? GetRefusal<T>(string field, Func<StartTrainingDto, T> getSent, T value) =>
        Failure is null ? null : new Refusal(start!.Training, Failure).GetError(field, getSent, value);

    private static string? Normalize(string? name) => string.IsNullOrEmpty(name) ? null : name;

    private string? GetRewardError(DecimalLimitsDto limits, decimal? value) =>
        LimitTexts.GetErrorOfRequired(limits, value) ?? LimitTexts.GetErrorOfDecimals(Options.RewardDecimals, value);

    private StartTrainingDto ToDto() => new()
    {
        Name = Normalize(Name),
        LargestMap = LargestMap,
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
                Side = stage.Side,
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
