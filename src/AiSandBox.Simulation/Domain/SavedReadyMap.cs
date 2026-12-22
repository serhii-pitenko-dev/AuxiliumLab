namespace AiSandBox.Simulation.Domain;

/// <summary>
/// The ready map of a series as it is saved. Not a part of <see cref="Series"/>, whose row is read and written with every
/// batch of results and must stay small.
/// </summary>
internal sealed class SavedReadyMap
{
    /// <param name="series">Can be new: the map gets its id when both are saved.</param>
    public SavedReadyMap(Series series, int formatVersion, byte[] body)
        : this(formatVersion, body)
    {
        Series = series;
        SeriesId = series.Id;
    }

    /// <summary>For EF Core.</summary>
    private SavedReadyMap(int formatVersion, byte[] body)
    {
        FormatVersion = formatVersion;
        Body = body;
    }

    public long SeriesId { get; private set; }

    /// <summary>Only for saving. Null when the map was read.</summary>
    public Series? Series { get; private set; }

    /// <summary>The version of the format of <see cref="Body"/>.</summary>
    public int FormatVersion { get; }

    /// <summary>JSON in UTF-8, see <see cref="SavedRecording.Body"/>.</summary>
    public byte[] Body { get; }
}
