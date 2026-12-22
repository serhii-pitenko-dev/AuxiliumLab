using System.Linq.Expressions;
using AiSandBox.Simulation.Contracts;
using static AiSandBox.Simulation.Contracts.RecordingLimits;

namespace AiSandBox.Simulation.Domain;

/// <summary>The one rule that decides whether an episode matches the recording settings of its series.</summary>
internal static class RecordingFilter
{
    /// <exception cref="InvalidEpisodeSetupException">A value is outside its limits or contradicts another one.</exception>
    public static void Check(RecordingSettings settings)
    {
        if (settings.Outcome is { } outcome && !Enum.IsDefined(outcome))
        {
            throw new InvalidEpisodeSetupException(
                nameof(RecordingSettings.Outcome), $"Outcome is {outcome}, which is not a known outcome.");
        }

        CheckSteps(nameof(RecordingSettings.StepsFrom), settings.StepsFrom);
        CheckSteps(nameof(RecordingSettings.StepsTo), settings.StepsTo);
        CheckPath(nameof(RecordingSettings.PathFrom), settings.PathFrom);
        CheckPath(nameof(RecordingSettings.PathTo), settings.PathTo);
        CheckOrder(nameof(RecordingSettings.StepsFrom), settings.StepsFrom, settings.StepsTo);
        CheckOrder(nameof(RecordingSettings.PathFrom), settings.PathFrom, settings.PathTo);
        if ((settings.PathFrom ?? settings.PathTo) is not null
            && settings.Outcome is not (null or EpisodeOutcome.ExitReached))
        {
            throw new InvalidEpisodeSetupException(
                nameof(RecordingSettings.Outcome),
                $"Outcome is {settings.Outcome}, but the path can be compared only for {EpisodeOutcome.ExitReached}.");
        }

        EpisodeSetupValidator.CheckLimits(
            nameof(RecordingSettings.Maximum), settings.Maximum, MinMaximum, MaxMaximum);
    }

    /// <summary>The rule for the program (compiled) and for the database (translated by EF Core).</summary>
    /// <param name="settings">Checked ones.</param>
    /// <remarks>
    /// The path is compared in whole hundredths with 64 bits: a division would round. Written with plain comparisons, so
    /// that both sides understand it.
    /// </remarks>
    public static Expression<Func<SeriesEpisodeResult, bool>> ToExpression(RecordingSettings settings)
    {
        var outcome = settings.Outcome;
        var stepsFrom = settings.StepsFrom;
        var stepsTo = settings.StepsTo;
        var pathFrom = ToHundredths(settings.PathFrom);
        var pathTo = ToHundredths(settings.PathTo);
        return result =>
            (outcome == null || result.Outcome == outcome)
            && (stepsFrom == null || result.Steps >= stepsFrom)
            && (stepsTo == null || result.Steps <= stepsTo)
            && ((pathFrom == null && pathTo == null)
                || (result.Outcome == EpisodeOutcome.ExitReached && result.ShortestPath != null))
            && (pathFrom == null || result.Steps * 100L >= pathFrom * result.ShortestPath)
            && (pathTo == null || result.Steps * 100L <= pathTo * result.ShortestPath);
    }

    /// <summary>Exact, because a checked limit has at most two decimals.</summary>
    private static long? ToHundredths(decimal? limit) => (long?)(limit * 100);

    private static void CheckSteps(string setting, int? value)
    {
        if (value is { } steps)
        {
            EpisodeSetupValidator.CheckLimits(setting, steps, MinSteps, MaxSteps);
        }
    }

    private static void CheckPath(string setting, decimal? value)
    {
        if (value is { } path && (path is < MinPath or > MaxPath || decimal.Round(path, PathDecimals) != path))
        {
            throw new InvalidEpisodeSetupException(
                setting,
                FormattableString.Invariant(
                    $"{setting} is {path}, but must be from {MinPath} to {MaxPath} with at most {PathDecimals} decimals."));
        }
    }

    private static void CheckOrder<T>(string setting, T? from, T? to)
        where T : struct, IComparable<T>
    {
        if (from is { } low && to is { } high && low.CompareTo(high) > 0)
        {
            throw new InvalidEpisodeSetupException(
                setting, FormattableString.Invariant($"{setting} is {low}, but must not be above the end of its range, {high}."));
        }
    }
}
