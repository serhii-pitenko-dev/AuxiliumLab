using System.Numerics;

namespace AiSandBox.SharedKernel;

/// <summary>
/// Random number generator PCG32 (XSH-RR, 64-bit state), a port of the reference code (https://www.pcg-random.org).
/// The same state and sequence give the same numbers on every machine and .NET version. Not thread-safe.
/// </summary>
public sealed class Pcg32
{
    private const ulong Multiplier = 6364136223846793005;

    private readonly ulong increment;
    private ulong current;

    public Pcg32(ulong state, ulong sequence)
    {
        unchecked
        {
            increment = (sequence << 1) | 1;
            Next();
            current += state;
            Next();
        }
    }

    public uint Next()
    {
        unchecked
        {
            var old = current;
            current = (old * Multiplier) + increment;
            var xorShifted = (uint)(((old >> 18) ^ old) >> 27);
            return BitOperations.RotateRight(xorShifted, (int)(old >> 59));
        }
    }

    /// <summary>
    /// A number from 0 to <paramref name="bound"/> - 1, each with the same probability. Uses more than one number of the
    /// sequence when a number is rejected.
    /// </summary>
    public uint Next(uint bound)
    {
        ArgumentOutOfRangeException.ThrowIfZero(bound);

        // 2^32 modulo bound: without that many lowest numbers the rest divides evenly by the bound.
        var threshold = unchecked(0u - bound) % bound;
        uint number;
        do
        {
            number = Next();
        }
        while (number < threshold);

        return number % bound;
    }
}
