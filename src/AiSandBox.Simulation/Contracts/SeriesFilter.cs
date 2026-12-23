namespace AiSandBox.Simulation.Contracts;

/// <summary>Which series a list has. A series must meet all given conditions; without any the list has all series.</summary>
public sealed record SeriesFilter
{
    /// <summary>Null: any.</summary>
    public SeriesOrigin? Origin { get; init; }

    /// <summary>The series is in one of them. Null: any.</summary>
    public IReadOnlyList<SeriesState>? States { get; init; }
}
