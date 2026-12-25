namespace AiSandBox.UI.Web.Api;

/// <summary>How an episode can end, for example <see cref="AiSandBox.Api.Dtos.LossCountDto.Outcome"/>.</summary>
internal static class EpisodeOutcomes
{
    public const string ExitReached = "ExitReached";
    public const string TurnLimitReached = "TurnLimitReached";
    public const string Caught = "Caught";
}
