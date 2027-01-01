using AiSandBox.Api.Dtos;
using AiSandBox.UI.Web.Features.EpisodeForms;

namespace AiSandBox.UI.Web.Features.Training.Start;

/// <summary>
/// A stage as its row in the form has it: its fields, and what follows from them in the training that the form has now. A row is
/// this object: two rows can have the same values, and the number of a row changes when others come and go.
/// </summary>
public sealed class TrainingStageFields(
    TrainingForm form, int? width, int? height, int? episodes, int? maxTurns, bool isMarked, decimal? typedEnemyCount = null)
{
    private readonly TrainingForm form = form;

    /// <summary>A copy.</summary>
    internal TrainingStageFields(TrainingStageFields original)
        : this(
            original.form, original.Width, original.Height, original.Episodes, original.MaxTurns, original.IsMarked,
            original.TypedEnemyCount)
    {
    }

    internal int? Width { get; set => Set(ref field, value); } = width;

    internal int? Height { get; set => Set(ref field, value); } = height;

    internal int? Episodes { get; set => Set(ref field, value); } = episodes;

    internal int? MaxTurns { get; set => Set(ref field, value); } = maxTurns;

    /// <summary>The mark <em>With enemies</em>. It counts only while the form has it, see <see cref="WithEnemies"/>.</summary>
    internal bool IsMarked { get; set => Set(ref field, value); } = isMarked;

    /// <summary>
    /// The number of enemies that the user has typed, as it stands in the field. Null: it follows the setting of the training. It is
    /// kept while the stage has no enemies, but has no meaning then.
    /// </summary>
    internal decimal? TypedEnemyCount { get; set => Set(ref field, value); } = typedEnemyCount;

    /// <summary>Of the map. Null while its size is empty or not valid.</summary>
    internal int? Cells =>
        IsWithin(form.Options.Width, Width) && IsWithin(form.Options.Height, Height) ? Width * Height : null;

    /// <summary>The maps of the stage have the enemies of the training.</summary>
    internal bool WithEnemies => form.Conditions.IsWithEnemies(this);

    /// <inheritdoc cref="TrainingConditions.GetEnemyCount(TrainingStageFields)"/>
    internal int? EnemyCount => form.Conditions.GetEnemyCount(this);

    /// <inheritdoc cref="TrainingConditions.GetEnemyRoom(TrainingStageFields)"/>
    internal EnemyRoom? EnemyRoom => form.Conditions.GetEnemyRoom(this);

    /// <inheritdoc cref="TrainingConditions.GetStepsPerGame"/>
    internal int? StepsPerGame => form.Conditions.GetStepsPerGame(this);

    internal int? Games => form.Conditions.GetGames(this);

    /// <inheritdoc cref="TrainingConditions.GetLongestEpisode"/>
    internal int? GetLongestEpisode(string side) => form.Conditions.GetLongestEpisode(this, side);

    /// <inheritdoc cref="TrainingForm.GetPenaltyPerStep"/>
    internal decimal? GetPenaltyPerStep(string side) => form.GetPenaltyPerStep(this, side);

    internal static bool IsWithin(LimitsDto limits, int? value) => value >= limits.Min && value <= limits.Max;

    /// <summary>The user changes the row.</summary>
    private void Set<T>(ref T field, T value)
    {
        if (!EqualityComparer<T>.Default.Equals(field, value))
        {
            field = value;
            form.FollowWithName();
        }
    }
}
