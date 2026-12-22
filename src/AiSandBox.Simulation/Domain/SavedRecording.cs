namespace AiSandBox.Simulation.Domain;

/// <summary>The recording of one episode as it is saved, always together with its <see cref="SeriesEpisodeResult"/>.</summary>
internal sealed class SavedRecording(long seriesId, int number, int formatVersion, DateTimeOffset saved, byte[] body)
{
    public long SeriesId { get; } = seriesId;

    /// <summary>The episode number, from 1.</summary>
    public int Number { get; } = number;

    /// <summary>The version of the format of <see cref="Body"/>.</summary>
    public int FormatVersion { get; } = formatVersion;

    public DateTimeOffset Saved { get; } = saved;

    /// <summary>JSON in UTF-8. The database keeps its content, not its text: spaces and the order of names can change.</summary>
    public byte[] Body { get; } = body;
}
