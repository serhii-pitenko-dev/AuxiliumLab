using AiSandBox.Api.Dtos;

namespace AiSandBox.UI.Web.Features.Sandbox.Player;

/// <param name="Steps">The steps of all actors that can be read. No step is added after the end.</param>
/// <param name="End">Null while the episode is being played by Host.</param>
internal sealed record EpisodeProgress(int Steps, EpisodeEnd? End);

/// <summary>How an episode ended. Without an outcome and a failure the user stopped it.</summary>
/// <param name="Turns">The turn of the last step.</param>
/// <param name="Outcome">ExitReached, TurnLimitReached or Caught.</param>
/// <param name="Failure">Only of a failed live run.</param>
/// <param name="CaughtBy">The number of the enemy that has caught the hero.</param>
/// <param name="HeroSteps">The steps of the hero alone. Null when they are not known.</param>
internal sealed record EpisodeEnd(
    int Turns, string? Outcome = null, LiveRunFailureDto? Failure = null, int? CaughtBy = null, int? HeroSteps = null);
