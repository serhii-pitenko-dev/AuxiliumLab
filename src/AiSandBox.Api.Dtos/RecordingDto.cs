namespace AiSandBox.Api.Dtos;

/// <param name="Summary">The same as in the list of recordings.</param>
/// <param name="Body">The episode step by step.</param>
public sealed record RecordingDto(RecordingSummaryDto Summary, RecordingBodyDto Body);
