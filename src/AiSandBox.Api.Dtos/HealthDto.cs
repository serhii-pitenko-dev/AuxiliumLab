namespace AiSandBox.Api.Dtos;

public sealed record HealthDto(string Status)
{
    public const string Healthy = "Healthy";
    public const string Unhealthy = "Unhealthy";
}
