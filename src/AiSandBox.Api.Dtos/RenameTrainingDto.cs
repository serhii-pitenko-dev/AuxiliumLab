namespace AiSandBox.Api.Dtos;

public sealed record RenameTrainingDto
{
    /// <summary>Required. 1 to 50 characters without spaces at its ends. Unique, ignoring case.</summary>
    public string? Name { get; init; }
}
