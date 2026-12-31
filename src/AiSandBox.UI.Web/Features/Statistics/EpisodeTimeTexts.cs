using AiSandBox.Api.Dtos;
using AiSandBox.UI.Web.Features.EpisodeForms;
using AiSandBox.UI.Web.Shell;

namespace AiSandBox.UI.Web.Features.Statistics;

/// <summary>The average time per episode of a stage, a training and a series: its names, what it means, and its values.</summary>
internal static class EpisodeTimeTexts
{
    public static readonly SettingText Average = new(
        "Average time per episode",
        "The running time divided by the ended episodes. Several episodes are played at the same time, so one episode alone takes "
        + "longer than this average: with n threads, or n games at the same time, up to about n times as long.");

    /// <summary>The head of the column in the table of the stages.</summary>
    public static readonly SettingText OfStage = Average with { Label = "Time per episode" };

    /// <summary>For a list of values by their labels. Null for all others.</summary>
    public static SettingText? Find(string label) => label == Average.Label ? Average : null;

    /// <summary>A dash when no episode has ended.</summary>
    public static string Get(double? seconds) => seconds is { } value ? Format.ShortDuration(value) : Format.None;

    /// <summary><c>0.0123 s with 12 threads</c>. The time alone when the threads are not known.</summary>
    public static string Get(SeriesDto series) => (series.SecondsPerEpisode, series.UsedThreads) switch
    {
        ({ } seconds, { } threads) =>
            $"{Get(seconds)} with {Format.Count(threads)} {(threads == 1 ? "thread" : "threads")}",
        var (seconds, _) => Get(seconds),
    };
}
