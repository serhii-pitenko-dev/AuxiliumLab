using AiSandBox.Api.Dtos;
using AiSandBox.SharedKernel;
using AiSandBox.UI.Web.Features.EpisodeForms;

namespace AiSandBox.UI.Web.Features.Training.Start;

/// <summary>
/// A stage as its row in the form has it: its fields, and what Host will calculate from them. A row is this object: two rows
/// can have the same values, and the number of a row changes when others come and go.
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

    /// <summary>The maps of the stage have the enemies of the training.</summary>
    internal bool WithEnemies => form.HasEnemies && (IsMarked || !form.HasMarks);

    /// <summary>Of the map. Null while its size is empty or not valid.</summary>
    internal int? Cells =>
        IsWithin(form.Options.Width, Width) && IsWithin(form.Options.Height, Height) ? Width * Height : null;

    /// <summary>
    /// The number that counts: the typed one, otherwise the calculated one. Null while a field it depends on is empty or not valid.
    /// </summary>
    internal int? EnemyCount => form.EnemyValue is null ? null
        : !WithEnemies ? 0
        : TypedEnemyCount is null ? form.GetEnemyCount(Cells is null ? null : Width, Cells is null ? null : Height)
        : EnemyAmounts.GetError(form.EnemyOptions, EnemyWay.FixedNumber, TypedEnemyCount, needsEnemies: true) is null
            ? (int)TypedEnemyCount
            : null;

    /// <summary>For the enemies on the maps of the stage. Null while its size is not valid.</summary>
    internal EnemyRoom? EnemyRoom => Cells is null ? null : form.GetEnemyRoom(Width!.Value, Height!.Value);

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
