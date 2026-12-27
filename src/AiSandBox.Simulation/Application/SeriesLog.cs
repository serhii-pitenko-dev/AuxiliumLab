using AiSandBox.Simulation.Contracts;
using AiSandBox.Simulation.Domain;
using Microsoft.Extensions.Logging;

namespace AiSandBox.Simulation.Application;

/// <summary>The messages about a series and its database, in one place because several classes write the same ones.</summary>
internal static partial class SeriesLog
{
    private static readonly Func<ILogger, long, int, IDisposable?> EpisodeScope =
        LoggerMessage.DefineScope<long, int>("Series {SeriesId}, episode {EpisodeNumber}");

    /// <summary>Every line written inside it gets the ids as properties, also the lines of other contexts.</summary>
    public static IDisposable? BeginEpisode(this ILogger logger, long seriesId, int episodeNumber) =>
        EpisodeScope(logger, seriesId, episodeNumber);

    public static void Accepted(this ILogger logger, Series series) =>
        logger.Accepted(
            series.Id,
            series.Settings,
            series.Seed,
            series.RequestedThreads,
            series.ReadyMap switch
            {
                null => "generated",
                { From: { } from } => $"from step {from.Step} of episode {from.Episode} of series {from.SeriesId}",
                _ => "from JSON",
            },
            series.Recording is { } recording ? recording : "off");

    public static void Started(this ILogger logger, Series series) =>
        logger.Started(series.Id, series.UsedThreads, series.Left);

    public static void Resumed(this ILogger logger, Series series) => logger.Resumed(series.Id, series.Left);

    public static void Stopped(this ILogger logger, Series series) =>
        logger.Stopped(series.Id, series.Won, series.Lost, series.Failed, series.Left);

    public static void Cancelled(this ILogger logger, Series series) => logger.Cancelled(
        series.Id, series.Settings, series.Seed, series.Won, series.Lost, series.Failed, series.Left);

    public static void Interrupted(this ILogger logger, Series series) =>
        logger.Interrupted(series.Id, series.Won, series.Lost, series.Failed, series.Left);

    /// <summary>The message for the state in which a run has left its series. None when it is still running.</summary>
    /// <param name="fault">The exception when the worker itself failed.</param>
    public static void RunEnded(this ILogger logger, Series series, Exception? fault = null)
    {
        switch (series.State)
        {
            case SeriesState.Completed:
                logger.Completed(series.Id, series.Won, series.Lost, series.Failed, series.RunningTime);
                break;
            case SeriesState.Stopped:
                logger.Stopped(series);
                break;
            case SeriesState.Failed:
                logger.Failed(
                    fault,
                    series.Id,
                    series.FailureReason,
                    series.LastErrorCode,
                    series.Won,
                    series.Lost,
                    series.Failed,
                    series.Left);
                break;
        }
    }

    /// <summary>What is wrong with the configured value. No message when nothing is.</summary>
    public static void WrongSetting(this ILogger logger, SeriesSetting setting)
    {
        if (setting.NotANumber is { } text)
        {
            logger.SettingNotANumber(setting.Key, text, setting.Used);
        }

        if (setting.TooLow is { } value)
        {
            logger.SettingTooLow(setting.Key, value, setting.Used);
        }
    }

    [LoggerMessage(
        LogLevel.Error,
        "Episode {EpisodeNumber} of series {SeriesId} failed: seed {Seed}, settings {Settings}")]
    public static partial void EpisodeFailed(
        this ILogger logger, Exception exception, int episodeNumber, long seriesId, long seed, SeriesSettings settings);

    [LoggerMessage(LogLevel.Error, "The worker failed in series {SeriesId}, and this could not be saved")]
    public static partial void FaultNotSaved(this ILogger logger, Exception exception, long seriesId);

    [LoggerMessage(LogLevel.Error, "The worker of the queue failed outside of a series or training; it tries again")]
    public static partial void WorkerFailed(this ILogger logger, Exception exception);

    [LoggerMessage(
        LogLevel.Warning,
        "Series {SeriesId} should use {Threads} threads, but 1 to {Processors} are possible; {UsedThreads} are used")]
    public static partial void ThreadsAdjusted(
        this ILogger logger, long seriesId, int threads, int processors, int usedThreads);

    [LoggerMessage(LogLevel.Warning, "The database is lost: {Reason}. No series and no training runs until it is back")]
    public static partial void DatabaseLost(this ILogger logger, string reason);

    [LoggerMessage(LogLevel.Warning, "The database is back")]
    public static partial void DatabaseBack(this ILogger logger);

    [LoggerMessage(LogLevel.Warning, "Setting {Key} is {Value}, which is not a whole number; {Used} is used")]
    private static partial void SettingNotANumber(this ILogger logger, string key, string value, int used);

    [LoggerMessage(LogLevel.Warning, "Setting {Key} is {Value}, which is too low; {Used} is used")]
    private static partial void SettingTooLow(this ILogger logger, string key, int value, int used);

    [LoggerMessage(LogLevel.Information, "{Recordings} recordings of series {SeriesId} deleted")]
    public static partial void RecordingsDeleted(this ILogger logger, int recordings, long seriesId);

    [LoggerMessage(LogLevel.Information, "Recording of episode {Episode} of series {SeriesId} deleted")]
    public static partial void RecordingDeleted(this ILogger logger, int episode, long seriesId);

    [LoggerMessage(
        LogLevel.Information,
        "Series {SeriesId} accepted: settings {Settings}, seed {Seed}, requested threads {Threads}, "
        + "map {MapSource}, recording {Recording}")]
    private static partial void Accepted(
        this ILogger logger,
        long seriesId,
        SeriesSettings settings,
        long seed,
        int? threads,
        string mapSource,
        object recording);

    [LoggerMessage(LogLevel.Information, "Series {SeriesId} started: {Threads} threads, {Left} episodes left")]
    private static partial void Started(this ILogger logger, long seriesId, int? threads, int left);

    [LoggerMessage(LogLevel.Information, "Series {SeriesId} resumed: {Left} episodes left")]
    private static partial void Resumed(this ILogger logger, long seriesId, int left);

    [LoggerMessage(
        LogLevel.Information,
        "Series {SeriesId} completed: {Won} won, {Lost} lost, {Failed} failed, running time {RunningTime}")]
    private static partial void Completed(
        this ILogger logger, long seriesId, int won, int lost, int failed, TimeSpan runningTime);

    [LoggerMessage(
        LogLevel.Information,
        "Series {SeriesId} stopped: {Won} won, {Lost} lost, {Failed} failed, {Left} left")]
    private static partial void Stopped(this ILogger logger, long seriesId, int won, int lost, int failed, int left);

    [LoggerMessage(
        LogLevel.Information,
        "Series {SeriesId} cancelled and deleted: settings {Settings}, seed {Seed}, "
        + "{Won} won, {Lost} lost, {Failed} failed, {Left} left")]
    private static partial void Cancelled(
        this ILogger logger, long seriesId, SeriesSettings settings, long seed, int won, int lost, int failed, int left);

    [LoggerMessage(
        LogLevel.Warning,
        "Series {SeriesId} interrupted, because Host or the database went down while it ran: "
        + "{Won} won, {Lost} lost, {Failed} failed, {Left} left")]
    private static partial void Interrupted(
        this ILogger logger, long seriesId, int won, int lost, int failed, int left);

    [LoggerMessage(
        LogLevel.Error,
        "Series {SeriesId} failed: {FailureReason}, last error {LastErrorCode}, "
        + "{Won} won, {Lost} lost, {Failed} failed, {Left} left")]
    private static partial void Failed(
        this ILogger logger,
        Exception? exception,
        long seriesId,
        SeriesFailureReason? failureReason,
        string? lastErrorCode,
        int won,
        int lost,
        int failed,
        int left);
}
