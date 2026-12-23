using AiSandBox.UI.Web.Api;

namespace AiSandBox.UI.Web.Features.Series.Executions;

/// <summary>A command on one series.</summary>
internal enum SeriesCommand
{
    Stop,
    Resume,
    Cancel,
}

internal static class SeriesCommands
{
    /// <summary>The commands that the state allows (spec 0007, requirement 3), in the order of their buttons.</summary>
    public static IReadOnlyList<SeriesCommand> GetAllowed(string state) => state switch
    {
        SeriesStates.Queued or SeriesStates.Running => [SeriesCommand.Stop, SeriesCommand.Cancel],
        SeriesStates.Stopped => [SeriesCommand.Resume, SeriesCommand.Cancel],
        SeriesStates.Interrupted => [SeriesCommand.Resume, SeriesCommand.Stop, SeriesCommand.Cancel],
        SeriesStates.Completed or SeriesStates.Failed => [SeriesCommand.Cancel],
        _ => [],
    };
}
