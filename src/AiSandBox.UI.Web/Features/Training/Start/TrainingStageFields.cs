using AiSandBox.Api.Dtos;

namespace AiSandBox.UI.Web.Features.Training.Start;

/// <summary>A stage as its row in the form has it: two fields, and what Host will calculate from them.</summary>
public sealed class TrainingStageFields
{
    private readonly TrainingForm form;

    internal TrainingStageFields(TrainingForm form, int side)
    {
        this.form = form;
        Side = side;
        Episodes = form.Options.Episodes.Default;
        MaxTurns = form.Options.DefaultTurnsPerSide * side;
    }

    /// <summary>Of the square map.</summary>
    internal int Side { get; }

    internal int? Episodes { get; set; }

    internal int? MaxTurns { get; set; }

    /// <summary>In steps. Null while a field it depends on is empty or not valid, as are the values below.</summary>
    internal int? LongestEpisode =>
        IsWithin(form.Options.MaxTurns, MaxTurns) && IsWithin(form.Options.ActorSpeed, form.ActorSpeed)
            && MaxTurns * form.ActorSpeed is { } steps && steps <= form.Options.MaxEpisodeSteps
            ? steps
            : null;

    internal decimal? PenaltyPerStep => form.GetPenaltyError(form.Penalty) is null ? form.Penalty / LongestEpisode : null;

    internal int? StepsPerGame => LongestEpisode is { } steps
        ? Math.Max(form.Options.Rollout.EpisodesPerGame * steps, form.Options.Rollout.MinStepsPerGame)
        : null;

    internal int? Games => StepsPerGame is { } steps
        ? Math.Clamp(form.Options.Rollout.Steps / steps, form.Options.Rollout.MinGames, form.Options.Rollout.MaxGames)
        : null;

    private static bool IsWithin(LimitsDto limits, int? value) => value >= limits.Min && value <= limits.Max;
}
