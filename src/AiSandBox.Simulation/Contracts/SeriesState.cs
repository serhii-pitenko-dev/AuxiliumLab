namespace AiSandBox.Simulation.Contracts;

/// <summary>The numbers are saved in the database.</summary>
public enum SeriesState
{
    /// <summary>Accepted, waits for its turn.</summary>
    Queued = 1,

    /// <summary>Its episodes are being run.</summary>
    Running = 2,

    /// <summary>Stopped by the user; its results are kept.</summary>
    Stopped = 3,

    /// <summary>Was running when Host or the database went down. Holds the queue until the user decides.</summary>
    Interrupted = 4,

    /// <summary>All episodes are done.</summary>
    Completed = 5,

    /// <summary>Ended because of errors, see <see cref="SeriesFailureReason"/>.</summary>
    Failed = 6,
}
