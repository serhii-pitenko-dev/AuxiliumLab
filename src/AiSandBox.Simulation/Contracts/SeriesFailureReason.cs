namespace AiSandBox.Simulation.Contracts;

/// <summary>Why a series is <see cref="SeriesState.Failed"/>. The numbers are saved in the database.</summary>
public enum SeriesFailureReason
{
    /// <summary>The number of failed episodes has reached the configured limit.</summary>
    FailedEpisodesLimitReached = 1,

    /// <summary>No episode is left and none has a valid result.</summary>
    NoValidResult = 2,

    /// <summary>The worker itself failed, outside of any episode.</summary>
    WorkerFault = 3,

    /// <summary>The ready map of the series could not be read when it was its turn; no episode has run.</summary>
    ReadyMapUnreadable = 4,

    /// <summary>The trained model of the series could not be loaded when it was its turn; no episode has run.</summary>
    ModelUnreadable = 5,
}
