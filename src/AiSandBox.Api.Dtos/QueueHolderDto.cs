namespace AiSandBox.Api.Dtos;

/// <summary>What the queue waits for: the one that runs, or an interrupted series that waits for the user.</summary>
/// <param name="Kind">Series or Training.</param>
/// <param name="Id">Of the series or the training.</param>
/// <param name="Name">Of the training. Null for a series, which has none.</param>
/// <param name="State">Running or, only for a series, Interrupted.</param>
public sealed record QueueHolderDto(string Kind, long Id, string? Name, string State)
{
    public const string Series = "Series";
    public const string Training = "Training";
}
