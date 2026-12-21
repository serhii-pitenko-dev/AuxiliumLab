using AiSandBox.SharedKernel;

namespace AiSandBox.Simulation.UnitTests;

/// <summary>The expected numbers are the published output of the reference code for state 42 and sequence 54.</summary>
[TestClass]
public sealed class Pcg32Tests
{
    private readonly Pcg32 random = new(state: 42, sequence: 54);

    [TestMethod]
    public void NumbersAreThoseOfTheReference()
    {
        uint[] expected = [0xa15c02b7, 0x7b47f409, 0xba1d3330, 0x83d2f293, 0xbfa4784b, 0xcbed606e];

        CollectionAssert.AreEqual(expected, expected.Select(_ => random.Next()).ToArray());
    }

    [TestMethod]
    public void BoundedNumbersSkipTheRejectedOnes()
    {
        // About half of the numbers are rejected; the second one is.
        uint[] expected = [559678134, 974992175, 64156306, 1067743306, 1273847917, 1069982636];

        CollectionAssert.AreEqual(expected, expected.Select(_ => random.Next(2147483649)).ToArray());
    }

    [TestMethod]
    public void BoundZeroIsRejected()
    {
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => random.Next(0));
    }
}
