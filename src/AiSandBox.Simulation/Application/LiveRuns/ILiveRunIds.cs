namespace AiSandBox.Simulation.Application.LiveRuns;

internal interface ILiveRunIds
{
    /// <summary>An id that no live run has ever had, also not before a restart of Host.</summary>
    Guid Create();
}
