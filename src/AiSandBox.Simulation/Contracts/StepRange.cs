namespace AiSandBox.Simulation.Contracts;

/// <summary>
/// Which steps of an episode are asked for: the first <see cref="Take"/> ones from the number <see cref="From"/> on or, when
/// <see cref="Before"/> is given, the last <see cref="Take"/> ones before that number. Always in ascending order.
/// </summary>
public sealed record StepRange
{
    /// <summary>The hero, for who does not know its id. No object of a world has this id: they begin with 1.</summary>
    public static readonly ActorId Hero = new(0);

    /// <summary>At least 1. Has no effect together with <see cref="Before"/>.</summary>
    public int From { get; init; } = StepLimits.MinFrom;

    /// <summary>At least 1.</summary>
    public int? Before { get; init; }

    /// <summary>At least 1.</summary>
    public int Take { get; init; } = StepLimits.MaxTake;

    /// <summary>
    /// Only the steps of this actor are given and counted by <see cref="Take"/>. They keep their numbers. <see cref="Hero"/> stands
    /// for the hero, whatever its id is. Null: the steps of all actors.
    /// </summary>
    public ActorId? Actor { get; init; }
}
