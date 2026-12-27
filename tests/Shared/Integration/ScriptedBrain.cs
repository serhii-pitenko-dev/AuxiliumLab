using System.Collections.Concurrent;
using AiSandBox.Simulation.Contracts;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace AiSandBox.IntegrationTests;

/// <summary>An episode as a test names it.</summary>
internal readonly record struct EpisodeKey(long SeriesSeed, int Number)
{
    /// <summary>The formula of the spec, written a second time on purpose.</summary>
    public long Seed
    {
        get
        {
            unchecked
            {
                var z = (ulong)SeriesSeed + ((ulong)Number * 0x9E3779B97F4A7C15);
                z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9;
                z = (z ^ (z >> 27)) * 0x94D049BB133111EB;
                return (long)(z ^ (z >> 31));
            }
        }
    }
}

/// <summary>
/// The real brain of Host, but a test can hold an episode back at its first decision or let it fail there. Keeps its
/// script and its memory over a restart of Host.
/// </summary>
internal sealed partial class ScriptedBrain
{
    private readonly ConcurrentDictionary<long, EpisodeKey> keysBySeed = [];
    private readonly ConcurrentQueue<EpisodeKey> started = [];
    private volatile TaskCompletionSource release = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Asked at the first decision of an episode.</summary>
    public Func<EpisodeKey, bool> Holds { get; set; } = _ => false;

    /// <summary>The exception of an episode that must fail, otherwise null.</summary>
    public Func<EpisodeKey, Exception?> Fails { get; set; } = _ => null;

    /// <summary>Gets every observation before the real brain decides.</summary>
    public Action<EpisodeKey, Observation> Observes { get; set; } = (_, _) => { };

    /// <summary>The action of an episode at a step (from 1) instead of that of the real brain. Null: the real one decides.</summary>
    public Func<EpisodeKey, int, ActorAction?> Plays { get; set; } = (_, _) => null;

    /// <summary>In the order of their first decision; an episode that ran twice is there twice.</summary>
    public IReadOnlyList<EpisodeKey> Started => [.. started];

    /// <summary>Before the series starts: the brain gets only the seeds of the episodes.</summary>
    public void Know(long seriesSeed, int episodes)
    {
        for (var number = 1; number <= episodes; number++)
        {
            var key = new EpisodeKey(seriesSeed, number);
            keysBySeed[key.Seed] = key;
        }
    }

    /// <summary>Lets the held episodes go on.</summary>
    /// <param name="holds">What is held from now on; nothing by default.</param>
    public void Release(Func<EpisodeKey, bool>? holds = null)
    {
        Holds = holds ?? (_ => false);
        Interlocked.Exchange(
            ref release, new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously)).SetResult();
    }

    /// <summary>Puts this brain in front of the registered one.</summary>
    public void Register(IServiceCollection services)
    {
        var real = services.Last(service => service.ServiceType == typeof(IDecisionService)).ImplementationType!;
        services.AddSingleton<IDecisionService>(provider => new Service(
            this,
            (IDecisionService)ActivatorUtilities.CreateInstance(provider, real),
            provider.GetRequiredService<ILoggerFactory>().CreateLogger("AiSandBox.Decision.ScriptedBrain")));
    }

    [LoggerMessage(LogLevel.Debug, "First decision of the episode with seed {Seed}")]
    private static partial void LogFirstDecision(ILogger logger, long seed);

    private sealed class Service(ScriptedBrain brain, IDecisionService real, ILogger logger) : IDecisionService
    {
        public IEpisodeDecisions StartEpisode(DecisionSetup setup) =>
            new Session(brain, brain.keysBySeed[setup.Seed], real.StartEpisode(setup), logger);
    }

    private sealed class Session(ScriptedBrain brain, EpisodeKey key, IEpisodeDecisions real, ILogger logger)
        : IEpisodeDecisions
    {
        private bool asked;
        private int step;

        public async ValueTask<IReadOnlyList<ActorDecision>> DecideAsync(
            IReadOnlyList<Observation> observations,
            CancellationToken cancellationToken)
        {
            if (!asked)
            {
                asked = true;
                var held = brain.release.Task;
                var holds = brain.Holds(key);
                LogFirstDecision(logger, key.Seed);
                brain.started.Enqueue(key);
                if (holds)
                {
                    await held.WaitAsync(cancellationToken);
                }

                if (brain.Fails(key) is { } exception)
                {
                    throw exception;
                }
            }

            brain.Observes(key, observations.Single());
            if (brain.Plays(key, ++step) is { } action)
            {
                return [new ActorDecision(observations.Single().ActorId, action)];
            }

            return await real.DecideAsync(observations, cancellationToken);
        }
    }
}
