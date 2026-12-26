namespace AiSandBox.UI.Web.Api;

/// <summary>The values of <see cref="AiSandBox.Api.Dtos.TrainingStageDto.State"/>.</summary>
internal static class TrainingStageStates
{
    public const string Waiting = "Waiting";

    /// <summary>Also the stage in which a training has failed.</summary>
    public const string Running = "Running";

    public const string Reached = "Reached";
    public const string NotReached = "NotReached";

    /// <summary>Instead of the two above when both sides learn.</summary>
    public const string Finished = "Finished";
}
