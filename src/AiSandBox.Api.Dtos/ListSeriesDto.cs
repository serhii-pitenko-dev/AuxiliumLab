namespace AiSandBox.Api.Dtos;

/// <summary>Which part of the list of series is asked for.</summary>
public sealed record ListSeriesDto
{
    public const int MinTake = 1;
    public const int MaxTake = 100;
    public const int DefaultTake = 20;

    public int Skip { get; init; }

    public int Take { get; init; } = DefaultTake;
}
