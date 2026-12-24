namespace AiSandBox.Simulation.Domain;

/// <summary>
/// The seeds of the episodes of a series: output <c>number</c> of SplitMix64 started with the series seed. Never change
/// the numbers it gives: a resumed series would go on with other episodes.
/// </summary>
internal static class EpisodeSeed
{
    /// <summary>"Training" in ASCII. Gives a training other maps than a series with the same seed.</summary>
    private const long TrainingMark = 0x547261696E696E67;

    /// <summary>The seed of an episode of a training.</summary>
    /// <param name="trainingSeed">Any 64-bit value.</param>
    /// <param name="number">From 1, through all stages, in the order in which the episodes start.</param>
    public static long DeriveForTraining(long trainingSeed, int number) => Derive(trainingSeed ^ TrainingMark, number);

    /// <param name="seriesSeed">Any 64-bit value.</param>
    /// <param name="number">The episode number, from 1.</param>
    public static long Derive(long seriesSeed, int number)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(number, 1);
        unchecked
        {
            var z = (ulong)seriesSeed + ((ulong)number * 0x9E3779B97F4A7C15);
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EB;
            return (long)(z ^ (z >> 31));
        }
    }
}
