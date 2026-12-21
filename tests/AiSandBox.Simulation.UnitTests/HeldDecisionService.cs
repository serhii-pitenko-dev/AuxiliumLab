using System.Threading.Channels;
using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.UnitTests;

/// <summary>Holds every decision until the test gives it. It ignores the token itself. For one episode.</summary>
internal sealed class HeldDecisionService : IDecisionService, IEpisodeDecisions
{
    private readonly Channel<HeldDecision> requests = Channel.CreateUnbounded<HeldDecision>();

    public IEpisodeDecisions StartEpisode(DecisionSetup setup) => this;

    public ValueTask<IReadOnlyList<ActorDecision>> DecideAsync(
        IReadOnlyList<Observation> observations,
        CancellationToken cancellationToken)
    {
        var decision = new HeldDecision(observations.Single(), cancellationToken);
        Assert.IsTrue(requests.Writer.TryWrite(decision));
        return new(decision.Answer);
    }

    /// <summary>Waits until the engine asks for the next decision.</summary>
    public async Task<HeldDecision> NextAsync(CancellationToken cancellationToken) =>
        await requests.Reader.ReadAsync(cancellationToken);
}

internal sealed class HeldDecision(Observation observation, CancellationToken token)
{
    private readonly TaskCompletionSource<IReadOnlyList<ActorDecision>> answer =
        new(TaskCreationOptions.RunContinuationsAsynchronously);

    public CancellationToken Token => token;

    public Task<IReadOnlyList<ActorDecision>> Answer => answer.Task;

    public void Give(ActorAction action) => answer.SetResult([new(observation.ActorId, action)]);

    public void Cancel() => answer.SetCanceled(token);
}
