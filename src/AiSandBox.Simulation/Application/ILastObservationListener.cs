using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.Application;

/// <summary>
/// A listener that also needs what the actor of the last step sees after it. No brain gets that, because there is nothing to decide
/// any more.
/// </summary>
internal interface ILastObservationListener : IEpisodeListener
{
    /// <summary>Called once, after the last step. Not when the episode was cancelled or has failed.</summary>
    ValueTask OnEndedAsync(Observation lastObservation);
}
