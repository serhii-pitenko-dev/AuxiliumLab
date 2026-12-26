using AiSandBox.Simulation.Contracts;
using AiSandBox.Simulation.Domain;

namespace AiSandBox.Simulation.UnitTests;

internal static class StepRanges
{
    /// <summary>The steps of all actors from a number on.</summary>
    public static StepPage GetSteps(this ViewedEpisode viewed, int from, int take) =>
        viewed.GetSteps(new StepRange { From = from, Take = take });
}
