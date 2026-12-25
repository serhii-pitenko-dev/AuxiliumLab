namespace AiSandBox.Api.Dtos;

/// <summary>As <see cref="LimitsDto"/>, for a value with decimals.</summary>
public sealed record DecimalLimitsDto(decimal Min, decimal Max, decimal Default);
