namespace AiSandBox.Api.Dtos;

/// <param name="InitialState">Can be sent unchanged as the map of a new series.</param>
/// <param name="Steps">
/// All steps. The state after one of them is the initial state with the changes of all steps up to it.
/// </param>
public sealed record RecordingBodyDto(MapDto InitialState, IReadOnlyList<RecordedStepDto> Steps);
