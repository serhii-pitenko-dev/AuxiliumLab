using AiSandBox.Simulation.Application;
using AiSandBox.Simulation.Contracts;
using Microsoft.Extensions.Logging;

namespace AiSandBox.Simulation.UnitTests;

/// <summary>The messages of an episode. How worlds are written: <see cref="TextWorld"/>.</summary>
[TestClass]
public sealed class EpisodeLoggingTests
{
    private readonly CollectingLogger logger = new();

    public required TestContext TestContext { get; init; }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task FinishedEpisodeHasStartStepsAndEnd(bool generated)
    {
        var decisions = new ScriptedDecisionService(ActorAction.Up, ActorAction.Stay);

        await RunAsync(decisions, new RecordingListener(), generated: generated);

        AssertMessages("finished", stepCount: 2);
        Assert.Contains("987654321", logger.Entries[0].Message);
        Assert.Contains("vision radius 7,", logger.Entries[0].Message);
        Assert.Contains("TurnLimitReached", logger.Entries[^1].Message);
    }

    [TestMethod]
    public async Task StepMessageHasObservationDecisionAndResult()
    {
        var decisions = new ScriptedDecisionService(ActorAction.Up, ActorAction.Stay);

        await RunAsync(decisions, new RecordingListener());

        // Position before the step, steps left, decision, result.
        var message = logger.Entries[1].Message;
        Assert.MatchesRegex(@"\(1, 0\).*\b3\b.*\bUp\b.*\bMoved\b", message);
        Assert.MatchesRegex(@"\(1, 1\).*\b2\b.*\bStay\b.*\bStayed\b", logger.Entries[2].Message);
    }

    [TestMethod]
    public async Task MessagesNameTheEnemiesAndTheActingActor()
    {
        await new EpisodeRunner(new ScriptedDecisionService(ActorAction.Stay, ActorAction.Left, ActorAction.Left), logger).RunAsync(
            new EpisodeSetup { Seed = 1, InitialState = TextWorld.Parse("A.1.E"), Enemies = new EnemySettings { VisionRadius = 9 } },
            new RecordingListener(),
            TestContext.CancellationToken);

        Assert.Contains("1 enemies with speed 2, vision radius 9, brain Chaser", logger.Entries[0].Message);
        Assert.Contains("Hero 1 at", logger.Entries[1].Message);
        Assert.Contains("Enemy 101 at", logger.Entries[2].Message);
        Assert.MatchesRegex(@"\bCaught\b.*\b1 steps of the hero\b.*\b3 steps of all actors", logger.Entries[^1].Message);
    }

    [TestMethod]
    public async Task CancelledEpisodeHasStartStepsAndEnd()
    {
        using var cancellation = new CancellationTokenSource();
        var decisions = new ScriptedDecisionService(ActorAction.Up, ActorAction.Stay);
        var listener = new RecordingListener { OnStep = _ => cancellation.Cancel() };

        await Assert.ThrowsAsync<OperationCanceledException>(() => RunAsync(decisions, listener, cancellation.Token));

        AssertMessages("cancelled", stepCount: 1);
    }

    [TestMethod]
    public async Task EpisodeCancelledBeforeItsStartHasStartAndEnd()
    {
        await Assert.ThrowsAsync<OperationCanceledException>(
            () => RunAsync(new ScriptedDecisionService(), new RecordingListener(), new CancellationToken(canceled: true)));

        AssertMessages("cancelled", stepCount: 0);
    }

    [TestMethod]
    public async Task EpisodeWithFailingBrainHasStartStepsAndEnd()
    {
        var number = 0;
        var decisions = new DelegateDecisionService(observation => ++number == 1
            ? ValueTask.FromResult<IReadOnlyList<ActorDecision>>([new(observation.ActorId, ActorAction.Up)])
            : throw new InvalidOperationException("planned failure"));

        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => RunAsync(decisions, new RecordingListener()));

        AssertMessages("failed", stepCount: 1);
    }

    [TestMethod]
    public async Task StepIsLoggedAlsoWhenTheCallersHandlingFails()
    {
        var decisions = new ScriptedDecisionService(ActorAction.Up);
        // Not a cancellation: the token of the episode is not cancelled.
        var listener = new RecordingListener { OnStep = _ => throw new OperationCanceledException("planned failure") };

        await Assert.ThrowsExactlyAsync<OperationCanceledException>(() => RunAsync(decisions, listener));

        AssertMessages("failed", stepCount: 1);
    }

    [TestMethod]
    public async Task InvalidSetupWritesNothing()
    {
        await Assert.ThrowsExactlyAsync<InvalidEpisodeSetupException>(() => new EpisodeRunner(
            new ScriptedDecisionService(), logger).RunAsync(
                new EpisodeSetup { Seed = 1 }, new RecordingListener(), TestContext.CancellationToken));

        Assert.IsEmpty(logger.Entries);
    }

    [TestMethod]
    public async Task WithoutDebugThereAreNoMessages()
    {
        logger.MinimumLevel = LogLevel.Information;

        await RunAsync(new ScriptedDecisionService(ActorAction.Up, ActorAction.Stay), new RecordingListener());
        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => RunAsync(
            new DelegateDecisionService(_ => throw new InvalidOperationException("planned failure")), new RecordingListener()));

        Assert.IsEmpty(logger.Entries);
    }

    private Task<EpisodeResult> RunAsync(
        IDecisionService decisions,
        IEpisodeListener listener,
        CancellationToken? cancellationToken = null,
        bool generated = false) =>
        new EpisodeRunner(decisions, logger).RunAsync(
            new EpisodeSetup
            {
                Seed = 987654321,
                Map = generated ? new MapSettings() : null,
                InitialState = generated ? null : TextWorld.Parse("..E/.A."),
                MaxTurns = 1,
                VisionRadius = 7,
            },
            listener,
            cancellationToken ?? TestContext.CancellationToken);

    /// <summary>One start message, one per applied step and one end message, all at Debug and without the exception.</summary>
    private void AssertMessages(string end, int stepCount)
    {
        var messages = logger.Entries.Select(entry => entry.Message).ToArray();
        Assert.HasCount(1 + stepCount + 1, messages, string.Join(Environment.NewLine, messages));
        Assert.Contains("started", messages[0]);
        for (var number = 1; number <= stepCount; number++)
        {
            Assert.StartsWith($"Step {number} ", messages[number]);
        }

        foreach (var word in new[] { "finished", "cancelled", "failed" })
        {
            Assert.HasCount(word == end ? 1 : 0, messages.Where(message => message.Contains(word, StringComparison.Ordinal)));
        }

        Assert.Contains(end, messages[^1]);
        Assert.IsTrue(logger.Entries.All(entry => entry.Level == LogLevel.Debug && entry.Exception is null));
    }

    private sealed record LogEntry(LogLevel Level, string Message, Exception? Exception);

    /// <summary>Keeps every message it gets, also one that was written although its level is off.</summary>
    private sealed class CollectingLogger : ILogger<EpisodeRunner>
    {
        public LogLevel MinimumLevel { get; set; } = LogLevel.Debug;

        public List<LogEntry> Entries { get; } = [];

        public bool IsEnabled(LogLevel logLevel) => logLevel >= MinimumLevel;

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public void Log<TState>(
            LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Entries.Add(new LogEntry(logLevel, formatter(state, exception), exception));
    }
}
