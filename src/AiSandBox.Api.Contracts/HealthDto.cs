namespace AiSandBox.Api.Contracts;

public sealed record HealthDto(string Status)
{
    public const string Healthy = "Healthy";
}
