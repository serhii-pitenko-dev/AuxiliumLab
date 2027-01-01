using AiSandBox.Api.Dtos;
using AiSandBox.UI.Web.Features.EpisodeForms;

namespace AiSandBox.UI.Web.Features.Training.Experiments;

/// <summary>A column of <see cref="ExperimentTable"/>.</summary>
/// <param name="Key">The same after every read. Of a setting one of <see cref="Api.VaryingSettings"/>.</param>
/// <param name="Label">Its header.</param>
/// <param name="GetValue">What it is sorted by: always of one type. Null: the variant has no value and is at the end.</param>
/// <param name="GetText">What the cell shows.</param>
internal sealed record ExperimentColumn(
    string Key, string Label, Func<ExperimentVariantDto, IComparable?> GetValue, Func<ExperimentVariantDto, string> GetText)
{
    /// <summary>The explanation of the header. Null: it has none.</summary>
    public SettingText? Help { get; init; }

    /// <summary>The largest value is the best, so the first click puts it first.</summary>
    public bool IsLargestFirst { get; init; }

    /// <summary>
    /// How well a variant has learned. It can only be compared among variants that have played the same stages, so these are sorted by
    /// their stages first, and those that have not completed are at the end.
    /// </summary>
    public bool IsResult { get; init; }

    /// <summary>The best one is highlighted.</summary>
    public bool HasBest { get; init; }

    public bool IsNumber { get; init; }

    /// <summary>For a setting: the one of a vision radius that stands under the brain, when a model plays.</summary>
    public Func<ExperimentVariantDto, string?> GetNote { get; init; } = _ => null;
}
