using AiSandBox.Api.Dtos;

namespace AiSandBox.UI.Web.Features.Sandbox.Player;

/// <param name="Steps">The steps that can be read. No step is added after the end.</param>
/// <param name="End">Null while the episode is being played by Host.</param>
internal sealed record EpisodeProgress(int Steps, EpisodeEnd? End);

/// <summary>How an episode ended. Without an outcome and a failure the user stopped it.</summary>
/// <param name="Turns">The turn of the last step.</param>
/// <param name="Outcome">ExitReached or TurnLimitReached.</param>
/// <param name="Failure">Only of a failed live run.</param>
internal sealed record EpisodeEnd(int Turns, string? Outcome = null, LiveRunFailureDto? Failure = null);
