using AiSandBox.Simulation.Contracts;
using AiSandBox.Simulation.Domain;
using Microsoft.Extensions.Logging;

namespace AiSandBox.Simulation.Application.Trainings;

/// <summary>The messages about trainings.</summary>
internal static partial class TrainingLog
{
    private static readonly Func<ILogger, long, IDisposable?> TrainingScope =
        LoggerMessage.DefineScope<long>("Training {TrainingId}");

    /// <summary>Every line written inside it gets the id as a property, also the lines of other contexts.</summary>
    public static IDisposable? BeginTraining(this ILogger logger, long trainingId) => TrainingScope(logger, trainingId);

    public static void Accepted(this ILogger logger, Training training) => logger.TrainingAccepted(
        training.Id,
        training.Name,
        training.Settings,
        string.Join(", ", training.Stages.Select(Describe)),
        training.Seed);

    public static void Started(this ILogger logger, Training training) =>
        logger.TrainingStarted(training.Id, training.Name);

    public static void Renamed(this ILogger logger, Training training, string earlierName) =>
        logger.TrainingRenamed(training.Id, earlierName, training.Name);

    public static void Cancelled(this ILogger logger, Training training) =>
        logger.TrainingCancelled(training.Id, training.Name, training.State);

    /// <param name="training">After the stage was saved.</param>
    /// <param name="stageNumber">Of the ended stage.</param>
    public static void StageEnded(this ILogger logger, Training training, int stageNumber)
    {
        var stage = training.Stages[stageNumber - 1];
        logger.TrainingStageEnded(
            stageNumber,
            stage.Settings.Width,
            stage.Settings.Height,
            training.Id,
            stage.State,
            stage.Episodes,
            stage.LatestWon,
            stage.LatestCaught,
            stage.LatestEpisodes,
            stage.RunningTime);
    }

    public static void Ended(this ILogger logger, Training training) =>
        logger.TrainingCompleted(training.Id, training.ThresholdNotReached);

    /// <param name="exception">Null when Host or the database went down while it ran.</param>
    public static void Failed(this ILogger logger, Training training, Exception? exception = null)
    {
        var failure = training.Failure!;
        if (failure.Stage is not { } stage)
        {
            if (failure.TrainerText is { } earlyText)
            {
                logger.TrainingFailedBeforeStagesWithText(exception, training.Id, failure.Reason, earlyText);
            }
            else
            {
                logger.TrainingFailedBeforeStages(exception, training.Id, failure.Reason);
            }

            return;
        }

        var settings = training.Stages[stage - 1].Settings;
        if (failure.TrainerText is { } text)
        {
            logger.TrainingFailedWithText(
                exception, training.Id, failure.Reason, stage, settings.Width, settings.Height, failure.Episodes, text);
        }
        else
        {
            logger.TrainingFailed(
                exception, training.Id, failure.Reason, stage, settings.Width, settings.Height, failure.Episodes);
        }
    }

    private static string Describe(TrainingStage stage)
    {
        var settings = stage.Settings;
        var enemies = settings.EnemyCount is { } count ? FormattableString.Invariant($", {count} enemies")
            : settings.WithEnemies ? ", enemies"
            : "";
        return FormattableString.Invariant(
            $"{stage.Number}. {settings.Width}x{settings.Height} ({settings.Episodes} episodes, {settings.MaxTurns} turns{enemies})");
    }

    [LoggerMessage(LogLevel.Error, "Training {TrainingId} failed: {FailureReason}, and this could not be saved")]
    public static partial void FailureNotSaved(
        this ILogger logger, Exception exception, long trainingId, TrainingFailureReason failureReason);

    [LoggerMessage(
        LogLevel.Information,
        "Training {TrainingId} accepted: {Name}, settings {Settings}, stages {Stages}, seed {Seed}")]
    private static partial void TrainingAccepted(
        this ILogger logger, long trainingId, string name, TrainingSettings settings, string stages, long seed);

    [LoggerMessage(LogLevel.Information, "Training {TrainingId} started: {Name}")]
    private static partial void TrainingStarted(this ILogger logger, long trainingId, string name);

    [LoggerMessage(LogLevel.Information, "Training {TrainingId} renamed from {EarlierName} to {Name}")]
    private static partial void TrainingRenamed(this ILogger logger, long trainingId, string earlierName, string name);

    [LoggerMessage(LogLevel.Information, "Training {TrainingId} cancelled and deleted: {Name}, it was {State}")]
    private static partial void TrainingCancelled(
        this ILogger logger, long trainingId, string name, TrainingState state);

    [LoggerMessage(
        LogLevel.Information,
        "Stage {Stage} ({Width}x{Height}) of training {TrainingId} ended: {Result}, {Episodes} episodes, "
        + "{Won} of the last {Latest} won, {Caught} caught, running time {RunningTime}")]
    private static partial void TrainingStageEnded(
        this ILogger logger,
        int stage,
        int width,
        int height,
        long trainingId,
        TrainingStageState result,
        long episodes,
        int won,
        int caught,
        int latest,
        TimeSpan runningTime);

    [LoggerMessage(
        LogLevel.Information,
        "Training {TrainingId} completed, ended by two stages below the threshold: {ThresholdNotReached}")]
    private static partial void TrainingCompleted(this ILogger logger, long trainingId, bool thresholdNotReached);

    [LoggerMessage(LogLevel.Error, "Training {TrainingId} failed: {FailureReason}, before the first stage")]
    private static partial void TrainingFailedBeforeStages(
        this ILogger logger, Exception? exception, long trainingId, TrainingFailureReason failureReason);

    [LoggerMessage(
        LogLevel.Error,
        "Training {TrainingId} failed: {FailureReason}, before the first stage. The trainer reported: {TrainerText}")]
    private static partial void TrainingFailedBeforeStagesWithText(
        this ILogger logger,
        Exception? exception,
        long trainingId,
        TrainingFailureReason failureReason,
        string trainerText);

    [LoggerMessage(
        LogLevel.Error,
        "Training {TrainingId} failed: {FailureReason}, stage {Stage} ({Width}x{Height}), {Episodes} saved episodes")]
    private static partial void TrainingFailed(
        this ILogger logger,
        Exception? exception,
        long trainingId,
        TrainingFailureReason failureReason,
        int stage,
        int width,
        int height,
        long? episodes);

    [LoggerMessage(
        LogLevel.Error,
        "Training {TrainingId} failed: {FailureReason}, stage {Stage} ({Width}x{Height}), {Episodes} saved episodes. "
        + "The trainer reported: {TrainerText}")]
    private static partial void TrainingFailedWithText(
        this ILogger logger,
        Exception? exception,
        long trainingId,
        TrainingFailureReason failureReason,
        int stage,
        int width,
        int height,
        long? episodes,
        string trainerText);
}
