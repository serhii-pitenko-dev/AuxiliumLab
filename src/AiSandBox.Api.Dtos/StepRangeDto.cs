namespace AiSandBox.Api.Dtos;

/// <summary>
/// Which steps are asked for: the first <see cref="Take"/> ones from the number <see cref="From"/> on, or the last
/// <see cref="Take"/> ones before the number <see cref="Before"/>. The answer has them in ascending order; its total is the
/// number of the steps of all actors.
/// </summary>
public sealed record StepRangeDto
{
    /// <summary>The only value of <see cref="Actor"/>.</summary>
    public const string Hero = "hero";

    /// <summary>At least 1. Omitted: 1.</summary>
    public int? From { get; init; }

    /// <summary>At least 1. Only without <see cref="From"/>.</summary>
    public int? Before { get; init; }

    /// <summary>1 to 100. Omitted: 100.</summary>
    public int? Take { get; init; }

    /// <summary>hero: only the steps of the hero, which keep their numbers. Omitted: those of all actors.</summary>
    public string? Actor { get; init; }
}
