using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Decision.Domain;

/// <summary>A brain. One instance decides for its actors in one episode.</summary>
internal interface IDecisionMaker
{
    /// <summary>Returns one decision for each observation.</summary>
    IReadOnlyList<ActorDecision> Decide(IReadOnlyList<Observation> observations);
}
