namespace AiSandBox.Api.Dtos;

/// <summary>A share with the numbers behind it.</summary>
/// <param name="Count">What is counted among them.</param>
/// <param name="Of">All of them.</param>
public sealed record CountedShareDto(long Count, long Of)
{
    /// <summary>0 to 1, not rounded. Null when there is nothing to divide by, which is not 0.</summary>
    public double? Value => Of == 0 ? null : (double)Count / Of;
}
