using AiSandBox.Api.Dtos;
using AiSandBox.UI.Web.Features.EpisodeForms;
using AiSandBox.UI.Web.Features.Statistics.Charts.Drawing;

namespace AiSandBox.UI.Web.Features.Statistics.Charts.Runs;

/// <summary>A brain of a side. Two models are the same when their ids are, whatever their names.</summary>
public readonly record struct SideBrain(string Brain, long? ModelId);

/// <summary>Who plays against whom in a series. Without enemies only the hero.</summary>
public sealed record BrainPair(SideBrain Hero, SideBrain? Enemies)
{
    public static BrainPair From(SeriesDto series) => new(
        new SideBrain(series.Brain, series.ModelId),
        series.Enemies is { Count: > 0 } enemies ? new SideBrain(enemies.Brain ?? "", enemies.ModelId) : null);

    /// <summary><c>PPO 30x30 b20 r5 #3 (deleted), id 3 against Chaser</c>, with long names shortened.</summary>
    public static string GetShortName(SeriesDto series) => GetName(series, ChartTexts.GetShortName);

    /// <summary>The same with the whole names.</summary>
    public static string GetFullName(SeriesDto series) => GetName(series, ChartTexts.GetFullName);

    private static string GetName(SeriesDto series, Func<string, long, string, string> getModel)
    {
        var hero = GetBrain(series.Brain, series.ModelId, series.ModelName, series.ModelDeleted);
        return series.Enemies is { Count: > 0 } enemies
            ? $"{hero} against {GetBrain(enemies.Brain ?? "", enemies.ModelId, enemies.ModelName, enemies.ModelDeleted)}"
            : hero;

        string GetBrain(string brain, long? modelId, string? modelName, bool isDeleted) => modelId is { } id
            ? getModel(modelName ?? brain, id, isDeleted ? " (deleted)" : "")
            : NameTexts.GetBrain(brain);
    }
}
