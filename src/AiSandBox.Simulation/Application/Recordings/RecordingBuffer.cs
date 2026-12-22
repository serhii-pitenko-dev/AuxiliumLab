namespace AiSandBox.Simulation.Application.Recordings;

/// <summary>
/// How much of the recordings (their JSON in UTF-8) can wait: with as much a save starts, and with as much waiting during a
/// save no new episode starts. Not a hard limit of memory, and no limit for one recording.
/// </summary>
/// <param name="Bytes">At least 1.</param>
internal sealed record RecordingBuffer(long Bytes)
{
    public const long DefaultBytes = 16 * 1024 * 1024;
}
