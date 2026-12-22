namespace AiSandBox.Simulation.Contracts;

/// <summary>A step of a recording. <see cref="Step"/> 0 is the initial state of the episode.</summary>
public sealed record RecordingStep(long SeriesId, int Episode, int Step);
