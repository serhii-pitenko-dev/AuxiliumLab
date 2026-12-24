namespace AiSandBox.Api.Dtos;

/// <summary>The place of a queued series or training in the one queue of both.</summary>
/// <param name="Before">How many series and trainings come before it, also the one that holds the queue.</param>
/// <param name="HeldBy">Null when nothing holds the queue: the first one is about to start.</param>
public sealed record QueuePlaceDto(int Before, QueueHolderDto? HeldBy);
