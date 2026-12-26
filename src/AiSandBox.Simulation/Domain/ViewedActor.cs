using AiSandBox.SharedKernel;
using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.Domain;

/// <summary>The hero or an enemy of an episode that is viewed.</summary>
/// <param name="Start">Its cell in the initial state.</param>
/// <param name="VisionRadius">See <see cref="EpisodeSetup.VisionRadius"/>.</param>
internal readonly record struct ViewedActor(int Id, Position Start, int VisionRadius)
{
    public bool SeesWholeMap => VisionRadius == EpisodeLimits.WholeMapVision;
}
