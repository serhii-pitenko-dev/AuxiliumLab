namespace AiSandBox.Simulation.Application.Recordings;

/// <summary>
/// The recordings that one run can still add to its series. Places are only taken: saved recordings cannot be deleted
/// while the series runs, and dropped results end the run.
/// </summary>
internal sealed class RecordingPlaces(int count)
{
    private int free = count;

    /// <summary>For any thread. Once false, it stays false.</summary>
    public bool AnyFree => Volatile.Read(ref free) > 0;

    /// <summary>Called only under the lock of the run, together with adding the result to the waiting ones.</summary>
    public bool TryTake()
    {
        if (free <= 0)
        {
            return false;
        }

        Volatile.Write(ref free, free - 1);
        return true;
    }
}
