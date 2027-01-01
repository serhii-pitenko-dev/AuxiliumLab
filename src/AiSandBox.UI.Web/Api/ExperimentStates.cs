namespace AiSandBox.UI.Web.Api;

/// <summary>The values of <see cref="AiSandBox.Api.Dtos.ExperimentStatusDto.State"/>.</summary>
internal static class ExperimentStates
{
    public const string Queued = "Queued";

    /// <summary>Also in the moment between two variants.</summary>
    public const string Running = "Running";

    /// <summary>No variant waits or runs, so nothing changes by itself any more.</summary>
    public const string Ended = "Ended";
}
