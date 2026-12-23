namespace AiSandBox.Api.Dtos;

/// <param name="Min">The smallest value.</param>
/// <param name="Max">The largest value.</param>
/// <param name="Default">What Host uses when the value is omitted. Null when it has no default.</param>
public sealed record LimitsDto(int Min, int Max, int? Default);
