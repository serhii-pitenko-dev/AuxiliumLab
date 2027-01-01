namespace AiSandBox.Simulation.Contracts;

/// <summary>A share with the numbers behind it, so that shares are always calculated from sums.</summary>
/// <param name="Count">What is counted among them.</param>
/// <param name="Of">All of them.</param>
public sealed record CountedShare(long Count, long Of)
{
    /// <summary>Not rounded. Null when there is nothing to divide by, which is not 0.</summary>
    public double? Value => Of == 0 ? null : (double)Count / Of;
}
