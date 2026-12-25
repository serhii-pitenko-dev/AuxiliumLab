using AiSandBox.Api.Dtos;

namespace AiSandBox.UI.Web.Features.Training.Start;

/// <summary>
/// A stage as its row in the form has it: its fields, and what Host will calculate from them. A row is this object: two rows
/// can have the same values, and the number of a row changes when others come and go.
/// </summary>
public sealed class TrainingStageFields
{
    private readonly TrainingForm form;

    internal TrainingStageFields(TrainingForm form, ProposedStageDto stage)
    {
        this.form = form;
        Width = stage.Width;
        Height = stage.Height;
        Episodes = stage.Episodes;
        MaxTurns = stage.MaxTurns;
    }

    /// <summary>A copy.</summary>
    internal TrainingStageFields(TrainingStageFields original)
    {
        form = original.form;
        Width = original.Width;
        Height = original.Height;
        Episodes = original.Episodes;
        MaxTurns = original.MaxTurns;
    }

    internal int? Width { get; set; }

    internal int? Height { get; set; }

    internal int? Episodes { get; set; }

    internal int? MaxTurns { get; set; }

    /// <summary>Of the map. Null while its size is empty or not valid.</summary>
    internal int? Cells =>
        IsWithin(form.Options.Width, Width) && IsWithin(form.Options.Height, Height) ? Width * Height : null;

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
