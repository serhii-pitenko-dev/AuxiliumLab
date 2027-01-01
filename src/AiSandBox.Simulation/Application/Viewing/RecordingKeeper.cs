using AiSandBox.Simulation.Contracts;
using AiSandBox.Simulation.Domain;

namespace AiSandBox.Simulation.Application.Viewing;

/// <summary>
/// Keeps the recording that was viewed last in memory, so that its steps can be read in pieces and the database is read
/// once. It is dropped when nobody has read it for <see cref="KeepTime"/>, when another one is viewed, and when it could
/// have been deleted.
/// </summary>
internal sealed class RecordingKeeper(IGetRecording getRecording, TimeProvider timeProvider) : IDisposable
{
    internal static readonly TimeSpan KeepTime = TimeSpan.FromMinutes(10);

    /// <summary>Protects the fields below and the entry. Held only for a moment.</summary>
    private readonly Lock gate = new();

    /// <summary>Null when nothing is kept.</summary>
    private Entry? kept;

    /// <summary>How often <see cref="Drop"/> was called, for whatever series.</summary>
    private long drops;

    private bool disposed;

    /// <summary>
    /// The recording from memory, or from the database when it is not there. Several readers wait for the same load.
    /// </summary>
    /// <param name="cancellationToken">Ends only the waiting of this reader, not the load.</param>
    /// <exception cref="SeriesNotFoundException">There is no such series.</exception>
    /// <exception cref="RecordingNotFoundException">The series has no recording of this episode.</exception>
    /// <exception cref="RecordingUnreadableException">The saved recording cannot be read.</exception>
    /// <exception cref="DatabaseNotReadyException">The database is needed and cannot be used now.</exception>
    public async Task<ViewedEpisode> GetAsync(long seriesId, int episode, CancellationToken cancellationToken)
    {
        while (true)
        {
            var entry = FindOrLoad(seriesId, episode);
            var viewed = await entry.Loading.WaitAsync(cancellationToken);
            if (IsCurrent(entry))
            {
                return viewed;
            }

            // Deleted while it was being read: the load can have seen it before the deletion.
        }
    }

    /// <summary>
    /// Called when the recordings of a series were deleted or could have been. A reader that waits for a load reads again.
    /// </summary>
    public void Drop(long seriesId)
    {
        lock (gate)
        {
            drops++;
            if (kept?.SeriesId == seriesId)
            {
                Forget(kept);
            }
        }
    }

    public void Dispose()
    {
        lock (gate)
        {
            disposed = true;
            if (kept is not null)
            {
                Forget(kept);
            }
        }
    }

    private Entry FindOrLoad(long seriesId, int episode)
    {
        lock (gate)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            if (kept is { } found
                && (found.SeriesId, found.Episode) == (seriesId, episode)
                && GetTimeLeft(found) > TimeSpan.Zero)
            {
                found.LastRead = timeProvider.GetTimestamp();
                return found;
            }

            if (kept is not null)
            {
                Forget(kept);
            }

            var entry = new Entry(seriesId, episode, drops) { LastRead = timeProvider.GetTimestamp() };

            // On another thread: nothing of the load runs under the lock. Without a token: it belongs to no reader.
            entry.Loading = Task.Run(() => LoadAsync(entry), CancellationToken.None);
            entry.Expiry = StartTimer(entry, KeepTime);
            kept = entry;
            return entry;
        }
    }

    private async Task<ViewedEpisode> LoadAsync(Entry entry)
    {
        try
        {
            var recording = await getRecording.ExecuteAsync(entry.SeriesId, entry.Episode, CancellationToken.None);
            var viewed = new ViewedEpisode(
                recording.InitialState,
                recording.VisionRadius,
                recording.EnemyVisionRadius,
                recording.ActorBrain,
                recording.EnemyBrain);
            foreach (var step in recording.Steps)
            {
                viewed.Append(step);
            }

            return viewed;
        }
        catch
        {
            // Before the readers get the exception, so whoever asks after it loads again.
            lock (gate)
            {
                Forget(entry);
            }

            throw;
        }
    }

    /// <summary>
    /// False when recordings were dropped since the load has begun and it is not certain that this one was not among them.
    /// </summary>
    private bool IsCurrent(Entry entry)
    {
        lock (gate)
        {
            return kept == entry || drops == entry.DropsBefore;
        }
    }

    /// <summary>
    /// A single timer: when the entry was read in the meantime, it is followed by one for the rest of the time.
    /// </summary>
    private ITimer StartTimer(Entry entry, TimeSpan dueTime) =>
        timeProvider.CreateTimer(_ => Expire(entry), null, dueTime, Timeout.InfiniteTimeSpan);

    private void Expire(Entry entry)
    {
        lock (gate)
        {
            if (kept != entry)
            {
                return;
            }

            var left = GetTimeLeft(entry);
            if (left <= TimeSpan.Zero)
            {
                Forget(entry);
                return;
            }

            entry.Expiry?.Dispose();
            entry.Expiry = StartTimer(entry, left);
        }
    }

    private TimeSpan GetTimeLeft(Entry entry) => KeepTime - timeProvider.GetElapsedTime(entry.LastRead);

    /// <summary>Called under the lock. The entry can have been replaced already.</summary>
    private void Forget(Entry entry)
    {
        entry.Expiry?.Dispose();
        entry.Expiry = null;
        if (kept == entry)
        {
            kept = null;
        }
    }

    /// <param name="dropsBefore">The number of drops when the load began.</param>
    private sealed class Entry(long seriesId, int episode, long dropsBefore)
    {
        public long SeriesId => seriesId;

        public int Episode => episode;

        public long DropsBefore => dropsBefore;

        /// <summary>Running or done, never a failed one while the entry is kept.</summary>
        public Task<ViewedEpisode> Loading { get; set; } = null!;

        public long LastRead { get; set; }

        public ITimer? Expiry { get; set; }
    }
}
