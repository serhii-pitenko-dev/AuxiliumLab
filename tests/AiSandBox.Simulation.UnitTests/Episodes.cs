using AiSandBox.Simulation.Application;
using AiSandBox.Simulation.Contracts;
using Microsoft.Extensions.Logging.Abstractions;

namespace AiSandBox.Simulation.UnitTests;

internal static class Episodes
{
    public static Task<EpisodeResult> RunAsync(
        IDecisionService decisions,
        EpisodeSetup setup,
        IEpisodeListener listener,
        CancellationToken cancellationToken) =>
        new EpisodeRunner(decisions, NullLogger<EpisodeRunner>.Instance).RunAsync(setup, listener, cancellationToken);

    /// <summary>The initial state that the caller gets for a generated map.</summary>
    public static async Task<WorldState> GenerateAsync(MapSettings map, long seed, CancellationToken cancellationToken)
    {
        var listener = new RecordingListener();
        var setup = new EpisodeSetup { Seed = seed, Map = map, MaxTurns = 1 };
        await RunAsync(new ScriptedDecisionService(ActorAction.Stay), setup, listener, cancellationToken);
        return listener.InitialStates.Single();
    }
}
