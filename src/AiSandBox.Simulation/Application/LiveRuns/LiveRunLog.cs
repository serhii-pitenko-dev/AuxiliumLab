using AiSandBox.Simulation.Contracts;
using Microsoft.Extensions.Logging;

namespace AiSandBox.Simulation.Application.LiveRuns;

/// <summary>The messages about live runs.</summary>
internal static partial class LiveRunLog
{
    private static readonly Func<ILogger, Guid, IDisposable?> LiveRunScope =
        LoggerMessage.DefineScope<Guid>("Live run {LiveRunId}");

    /// <summary>Every line written inside it gets the id as a property, also the lines of other contexts.</summary>
    public static IDisposable? BeginLiveRun(this ILogger logger, Guid id) => LiveRunScope(logger, id);

    [LoggerMessage(LogLevel.Information, "Live run {LiveRunId} started: settings {Settings}, seed {Seed}")]
    public static partial void LiveRunStarted(this ILogger logger, Guid liveRunId, LiveRunSettings settings, long seed);

    /// <param name="logger">Of the live run.</param>
    /// <param name="liveRunId">Of the live run.</param>
    /// <param name="outcome">Of its episode.</param>
    /// <param name="turns">Of its episode.</param>
    /// <param name="steps">Of the hero.</param>
    /// <param name="allSteps">Of all actors.</param>
    [LoggerMessage(
        LogLevel.Information,
        "Live run {LiveRunId} completed: {Outcome}, {Turns} turns, {Steps} steps, {AllSteps} of all actors")]
    public static partial void LiveRunCompleted(
        this ILogger logger, Guid liveRunId, EpisodeOutcome outcome, int turns, int steps, int allSteps);

    [LoggerMessage(LogLevel.Information, "Live run {LiveRunId} stopped after {Steps} steps")]
    public static partial void LiveRunStopped(this ILogger logger, Guid liveRunId, int steps);

    [LoggerMessage(LogLevel.Information, "Live run {LiveRunId} cancelled")]
    public static partial void LiveRunCancelled(this ILogger logger, Guid liveRunId);

    [LoggerMessage(LogLevel.Information, "Live run {LiveRunId} saved as series {SeriesId}")]
    public static partial void LiveRunSaved(this ILogger logger, Guid liveRunId, long seriesId);

    [LoggerMessage(LogLevel.Error, "Live run {LiveRunId} failed at step {Step}: seed {Seed}, settings {Settings}")]
    public static partial void LiveRunFailed(
        this ILogger logger, Exception exception, Guid liveRunId, int step, long seed, LiveRunSettings settings);
}
