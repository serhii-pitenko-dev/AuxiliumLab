using AiSandBox.Simulation.Domain;

namespace AiSandBox.Simulation.UnitTests;

/// <summary>
/// The expected numbers come from a separate implementation of SplitMix64; those for 1234567 are the commonly published
/// test values.
/// </summary>
[TestClass]
public sealed class EpisodeSeedTests
{
    [TestMethod]
    [DataRow(1234567L, 1, 6457827717110365317L)]
    [DataRow(1234567L, 2, 3203168211198807973L)]
    [DataRow(1234567L, 3, -8629252141511181193L)]
    [DataRow(1234567L, 1_000_000, 7247091933065015275L)]
    [DataRow(0L, 1, -2152535657050944081L)]
    [DataRow(0L, 2, 7960286522194355700L)]
    [DataRow(0L, 3, 487617019471545679L)]
    [DataRow(-1L, 1, -1956407806741107680L)]
    [DataRow(-1L, 2, -1612297016619662647L)]
    [DataRow(-1L, 3, 4048727598324417001L)]
    [DataRow(long.MinValue, 1, 5196802822362493915L)]
    [DataRow(long.MaxValue, 1, 3055647633038352039L)]
    public void SeedIsTheOutputOfSplitMix64(long seriesSeed, int number, long expected) =>
        Assert.AreEqual(expected, EpisodeSeed.Derive(seriesSeed, number));

    [TestMethod]
    public void EpisodeNumbersStartAtOne() =>
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => EpisodeSeed.Derive(1, 0));
}
