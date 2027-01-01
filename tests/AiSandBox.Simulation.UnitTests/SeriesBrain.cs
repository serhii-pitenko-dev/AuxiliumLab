using System.Collections.Concurrent;
using AiSandBox.SharedKernel;
using AiSandBox.Simulation.Contracts;
using AiSandBox.Simulation.Domain;

namespace AiSandBox.Simulation.UnitTests;

/// <summary>An episode as a test names it.</summary>
internal readonly record struct EpisodeKey(long SeriesSeed, int Number);

/// <summary>
/// Plays the episodes of series on a map of two cells with one step each: every third number is lost, the others are won.
/// A test can hold episodes back and end them one by one. It ignores the token, like a brain that is busy.
/// </summary>
internal sealed class SeriesBrain(StateWatch watch) : IDecisionService
{
    public static readonly MapSettings Map = new() { Width = 2, Height = 1, BlockSharePercent = 0 };

    private readonly ConcurrentDictionary<long, EpisodeKey> keysBySeed = [];
    private readonly ConcurrentDictionary<EpisodeKey, TaskCompletionSource> held = [];
    private readonly ConcurrentQueue<EpisodeKey> started = [];

    /// <summary>Asked at the start of an episode.</summary>
    public Func<EpisodeKey, bool> Holds { get; set; } = _ => false;

    /// <summary>Called for every episode that is not held back; can throw.</summary>
    public Action<EpisodeKey> OnPlay { get; set; } = _ => { };

    /// <summary>Replaces the action of every step, for other maps. Null: as described above.</summary>
    public Func<Observation, ActorAction>? Acts { get; set; }

    /// <summary>The action of an episode at a step (from 1), for scripts that differ by episode. Goes before the rest.</summary>
    public Func<EpisodeKey, int, ActorAction>? Plays { get; set; }

    /// <summary>What a decision at a step (from 1) has with it when the episode asks for probabilities. Null: nothing.</summary>
    public Func<EpisodeKey, int, MoveProbabilities>? Probabilities { get; set; }

    /// <summary>In the order of their first steps; an episode that ran twice is there twice.</summary>
    public IReadOnlyList<EpisodeKey> Started => [.. started];

    /// <summary>Must be called before the series starts: the brain gets only the seeds of the episodes.</summary>
    public void Know(long seriesSeed, int episodes)
    {
        for (var number = 1; number <= episodes; number++)
        {
            keysBySeed[EpisodeSeed.Derive(seriesSeed, number)] = new EpisodeKey(seriesSeed, number);
        }
    }

    public static EpisodeOutcome GetOutcome(int number) =>
        number % 3 == 0 ? EpisodeOutcome.TurnLimitReached : EpisodeOutcome.ExitReached;

    public Task UntilStartedAsync(int count) =>
        watch.UntilAsync(() => started.Count >= count, $"{count} episodes have started");

    public void Finish(EpisodeKey key) => held[key].SetResult();

    public void Fail(EpisodeKey key, Exception exception) => held[key].SetException(exception);

    public IEpisodeDecisions StartEpisode(DecisionSetup setup) => new Session(this, keysBySeed[setup.Seed], setup.WithProbabilities);

    private async ValueTask<IReadOnlyList<ActorDecision>> DecideAsync(
        EpisodeKey key, int step, Observation observation)
    {
        // Only the first step of an episode is a start.
        if (observation.PreviousResult is not null)
        {
            return [new ActorDecision(observation.ActorId, Plays?.Invoke(key, step) ?? Acts!(observation))];
        }

        TaskCompletionSource? release = null;
        if (Holds(key))
        {
            release = held[key] = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        }

        started.Enqueue(key);
        watch.Pulse();
        if (release is not null)
        {
            await release.Task;
        }
        else
        {
            OnPlay(key);
        }

        var towardsExit = observation.Position == new Position(0, 0) ? ActorAction.Right : ActorAction.Left;
        var action = GetOutcome(key.Number) == EpisodeOutcome.ExitReached ? towardsExit : ActorAction.Stay;
        return
        [
            new ActorDecision(
                observation.ActorId, Plays?.Invoke(key, step) ?? Acts?.Invoke(observation) ?? action),
        ];
    }

    private sealed class Session(SeriesBrain brain, EpisodeKey key, bool withProbabilities) : IEpisodeDecisions
    {
        private int step;

        public async ValueTask<IReadOnlyList<ActorDecision>> DecideAsync(
            IReadOnlyList<Observation> observations,
            CancellationToken cancellationToken)
        {
            var decided = await brain.DecideAsync(key, ++step, observations.Single());
            return withProbabilities && brain.Probabilities is { } get
                ? [decided.Single() with { Probabilities = get(key, step) }]
                : decided;
        }
    }
}
