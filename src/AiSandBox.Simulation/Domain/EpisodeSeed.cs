namespace AiSandBox.Simulation.Domain;

/// <summary>
/// The seeds of the episodes of a series: output <c>number</c> of SplitMix64 started with the series seed. Never change
/// the numbers it gives: a resumed series would go on with other episodes.
/// </summary>
internal static class EpisodeSeed
{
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
