using AiSandBox.Api.Dtos;
using AiSandBox.SharedKernel;
using AiSandBox.UI.Web.Api;

namespace AiSandBox.UI.Web.Features.EpisodeForms;

/// <summary>What a form of episode settings is filled with from a <see cref="FormSource"/>: always the saved values.</summary>
internal sealed record EpisodeValues
{
    public required EpisodeSettings Settings { get; init; }

    /// <summary>Of the model of the hero, so that it is there without the list of the models.</summary>
    public required string? ModelName { get; init; }

    /// <inheritdoc cref="ModelName"/>
    public required string? EnemyModelName { get; init; }

    /// <summary>The series to repeat, with its other settings. Null for a stage of a training.</summary>
    public SeriesDto? Series { get; init; }

    /// <summary>For <see cref="FormSource.Remarks"/>.</summary>
    public IReadOnlyList<string> Remarks { get; init; } = [];

    /// <summary>Not for a series on a ready map.</summary>
    public static EpisodeValues From(SeriesDto series)
    {
        var settings = EpisodeSettings.From(series);
        List<string> remarks = [];
        if (series.ModelDeleted)
        {
            settings = settings with { Brain = null, ModelId = null };
            remarks.Add(GetRemarkOfDeleted(ActorSides.Hero, series.ModelName));
        }

        if (series.Enemies.ModelDeleted)
        {
            settings = settings with { EnemyBrain = null, EnemyModelId = null };
            remarks.Add(GetRemarkOfDeleted(ActorSides.Enemy, series.Enemies.ModelName));
        }

        return new EpisodeValues
        {
            Settings = settings,
            ModelName = series.ModelName,
            EnemyModelName = series.Enemies.ModelName,
            Series = series,
            Remarks = remarks,
        };
    }

    /// <summary>
    /// The conditions of a stage, with the models that the training has now. A side that did not learn has the brain or model that
    /// played it.
    /// </summary>
    /// <param name="training">Can also be one that has no model of a side that learns: then its brain is empty.</param>
    /// <param name="stage">One of its stages.</param>
    /// <param name="options">For the brain of enemies that the training does not have.</param>
    public static EpisodeValues From(TrainingDto training, TrainingStageDto stage, OptionsDto options)
    {
        var enemies = training.Enemies;
        var amount = EnemyAmounts.Get(enemies);
        var hasEnemies = amount is { Value: > 0 };
        var hero = GetPlayer(
            training, ActorSides.Hero, new BrainChoice(training.Brain, training.ModelId), training.ModelName, training.ModelDeleted);
        var enemy = hasEnemies
            ? GetPlayer(
                training, ActorSides.Enemy, new BrainChoice(enemies.Brain, enemies.ModelId), enemies.ModelName, enemies.ModelDeleted)
            : new Player(new BrainChoice(options.Enemies.DefaultBrain));
        return new EpisodeValues
        {
            Settings = new EpisodeSettings
            {
                Width = stage.Width,
                Height = stage.Height,
                BlockSharePercent = training.BlockSharePercent,
                MaxTurns = stage.MaxTurns,
                ActorSpeed = training.ActorSpeed,
                VisionRadius = training.VisionRadius,
                Brain = hero.Choice.Brain,
                ModelId = hero.Choice.ModelId,
            }.WithEnemies(enemies) with
            {
                // The number that was typed for the stage does not follow from the setting of the training.
                EnemyWay = stage.IsEnemyCountTyped ? EnemyWay.FixedNumber : EnemyAmounts.GetWay(enemies.Way),
                EnemyValue = !stage.WithEnemies ? 0 : stage.IsEnemyCountTyped ? stage.EnemyCount : amount?.Value,
                EnemyBrain = enemy.Choice.Brain,
                EnemyModelId = enemy.Choice.ModelId,
            },
            ModelName = hero.ModelName,
            EnemyModelName = enemy.ModelName,
            // The brain of enemies that are not there is not needed.
            Remarks = [.. new[] { hero.Remark, stage.WithEnemies ? enemy.Remark : null }.OfType<string>()],
        };
    }

    /// <param name="side">One of <see cref="ActorSides"/>.</param>
    /// <param name="name">The last one of the model.</param>
    public static string GetRemarkOfDeleted(string side, string? name) =>
        $"The model {(name is null ? "" : $"{name} ")}of {GetSide(side)} is deleted. Choose another brain.";

    private static Player GetPlayer(TrainingDto training, string side, BrainChoice opponent, string? modelName, bool isDeleted) =>
        training.Sides.FirstOrDefault(item => item.Side == side) is { } learner
            ? learner.HasUsableModel
                ? new Player(BrainChoice.Of(training.Id), training.Name)
                : new Player(
                    new BrainChoice(Brain: null),
                    Remark: $"The training has no model of {GetSide(side)} that can be chosen. Choose another brain.")
            : isDeleted
                ? new Player(new BrainChoice(Brain: null), Remark: GetRemarkOfDeleted(side, modelName))
                : new Player(opponent, modelName);

    private static string GetSide(string side) => side == ActorSides.Hero ? "the hero" : "the enemies";

    /// <param name="Choice">Without a brain when the user has to choose one.</param>
    private sealed record Player(BrainChoice Choice, string? ModelName = null, string? Remark = null);
}
