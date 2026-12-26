using AiSandBox.Api.Dtos;

namespace AiSandBox.UI.Web.Features.Training.Start;

/// <summary>
/// A stage as its row in the form has it: its fields, and what Host will calculate from them. A row is this object: two rows
/// can have the same values, and the number of a row changes when others come and go.
/// </summary>
public sealed class TrainingStageFields
{
    private readonly TrainingForm form;

    /// <param name="form">The form with the row.</param>
    /// <param name="stage">The values.</param>
    /// <param name="isMarked">See <see cref="IsMarked"/>.</param>
    internal TrainingStageFields(TrainingForm form, ProposedStageDto stage, bool isMarked)
    {
        this.form = form;
        Width = stage.Width;
        Height = stage.Height;
        Episodes = stage.Episodes;
        MaxTurns = stage.MaxTurns;
        IsMarked = isMarked;
    }

    /// <summary>A copy.</summary>
    internal TrainingStageFields(TrainingStageFields original)
    {
        form = original.form;
        Width = original.Width;
        Height = original.Height;
        Episodes = original.Episodes;
        MaxTurns = original.MaxTurns;
        IsMarked = original.IsMarked;
    }

    internal int? Width { get; set; }

    internal int? Height { get; set; }

    internal int? Episodes { get; set; }

    internal int? MaxTurns { get; set; }

    /// <summary>The mark <em>With enemies</em>. It counts only while the form has it, see <see cref="WithEnemies"/>.</summary>
    internal bool IsMarked { get; set; }

    /// <summary>The maps of the stage have the enemies of the training.</summary>
    internal bool WithEnemies => form.HasEnemies && (IsMarked || !form.HasMarks);

    /// <summary>Of the map. Null while its size is empty or not valid.</summary>
    internal int? Cells =>
        IsWithin(form.Options.Width, Width) && IsWithin(form.Options.Height, Height) ? Width * Height : null;

    /// <summary>
    /// In steps of an actor of a side that learns. Null while a field it depends on is empty or not valid, as are the values below.
    /// </summary>
    internal int? GetLongestEpisode(string side) =>
        IsWithin(form.Options.MaxTurns, MaxTurns) && form.GetSpeed(side) is { } speed
            && MaxTurns * speed is { } steps && steps <= form.Options.MaxEpisodeSteps
            ? steps
            : null;

    internal decimal? GetPenaltyPerStep(string side) => form.GetPenaltyOfSteps(side) / GetLongestEpisode(side);

    /// <summary>Null also with enemies: there a rollout is not measured in steps.</summary>
    internal int? StepsPerGame => !form.HasEnemies && GetLongestEpisode(ActorSides.Hero) is { } steps
        ? Math.Max(form.Options.Rollout.EpisodesPerGame * steps, form.Options.Rollout.MinStepsPerGame)
        : null;

    internal int? Games => form.HasEnemies
        ? form.Options.Rollout.GamesWithEnemies
        : StepsPerGame is { } steps
            ? Math.Clamp(form.Options.Rollout.Steps / steps, form.Options.Rollout.MinGames, form.Options.Rollout.MaxGames)
            : null;

    internal static bool IsWithin(LimitsDto limits, int? value) => value >= limits.Min && value <= limits.Max;
}
