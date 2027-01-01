using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Statistics.UnitTests;

/// <summary>Answers of Simulation.</summary>
internal static class TestResults
{
    public static OutcomeTotals Totals(EpisodeOutcome outcome, int episodes, long steps, long blocked) => new()
    {
        Outcome = outcome,
        Episodes = episodes,
        Steps = steps,
        MedianSteps = 1,
        MinSteps = 1,
        MaxSteps = 1,
        Turns = episodes,
        MedianTurns = 1,
        MinTurns = 1,
        MaxTurns = 1,
        BlockedSteps = blocked,
        EpisodesWithCollisions = episodes,
        WalkedIntoEnemy = 0,
        EnemySteps = 0,
        EnemyStepsBlockedByEnemy = 0,
        EpisodesWithShortestPath = episodes,
        PathRatios = episodes,
    };

    public static SeriesResults Generated(long id = 1) => new(
        new SeriesProgress
        {
            Id = id,
            State = SeriesState.Completed,
            Settings = new SeriesSettings { Episodes = 10 },
            Model = null,
            EnemyModel = null,
            ReadyMap = null,
            Recording = null,
            Recordings = 0,
            Seed = 5,
            Threads = 1,
            RequestedThreads = null,
            UsedThreads = null,
            Won = 0,
            Lost = 0,
            Failed = 0,
            Done = 0,
            Left = 10,
            RunningSeconds = 0,
            SecondsPerEpisode = null,
            EpisodesPerSecond = null,
            SecondsLeft = null,
            Created = DateTimeOffset.UnixEpoch,
            FirstStarted = null,
            Ended = null,
            FailureReason = null,
            LastErrorCode = null,
            Queue = null,
        },
        ReadyMap: null,
        Outcomes: []);
}
