namespace AiSandBox.Statistics.Contracts;

/// <param name="Average">The mean of all values.</param>
/// <param name="Median">The mean of the two middle values when their number is even.</param>
/// <param name="Min">The smallest value.</param>
/// <param name="Max">The largest value.</param>
public sealed record ValueSpread(double Average, double Median, int Min, int Max);
