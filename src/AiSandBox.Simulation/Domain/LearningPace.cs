using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.Domain;

/// <summary>
/// How fast the running stage goes, and from it how long the training will still take. The speed is that of the latest whole
/// learnings of the stage, each with the playing before it and the pause for it: as few as have at least
/// <see cref="MinLearnings"/> learnings and <see cref="MinEpisodes"/> ended episodes. All times are given by the caller.
/// </summary>
internal sealed class LearningPace
{
    internal const int MinLearnings = 3;
    internal const int MinEpisodes = 30;

    /// <summary>For each learning what has passed since the one before, or since the start of the stage. The oldest first.</summary>
    private readonly Queue<(TimeSpan Time, long Episodes)> window = [];

    private TimeSpan windowTime;
    private long windowEpisodes;

    // At the last learning, or at the start of the stage.
    private TimeSpan lastTime;
    private long lastEpisodes;

    private long neededEpisodes;
    private long waitingEpisodes;

    private bool IsKnown => window.Count >= MinLearnings && windowEpisodes >= MinEpisodes;

    /// <param name="episodes">Those of the settings of the stage.</param>
    /// <param name="waiting">Those of all stages after it.</param>
    /// <param name="now">Any time that only grows, for example the running time of the training.</param>
    public void StartStage(long episodes, long waiting, TimeSpan now)
    {
        window.Clear();
        (windowTime, windowEpisodes) = (TimeSpan.Zero, 0);
        (lastTime, lastEpisodes) = (now, 0);
        (neededEpisodes, waitingEpisodes) = (episodes, waiting);
    }

    /// <summary>After an answer of the trainer with which at least one side has learned: once, also when both have.</summary>
    /// <param name="ended">All episodes of the stage that have ended until now.</param>
    /// <param name="now">See <see cref="StartStage"/>.</param>
    public void AddLearning(long ended, TimeSpan now)
    {
        var (time, episodes) = (now - lastTime, ended - lastEpisodes);
        (lastTime, lastEpisodes) = (now, ended);
        window.Enqueue((time, episodes));
        windowTime += time;
        windowEpisodes += episodes;
        while (window.Count > MinLearnings && windowEpisodes - window.Peek().Episodes >= MinEpisodes)
        {
            var oldest = window.Dequeue();
            windowTime -= oldest.Time;
            windowEpisodes -= oldest.Episodes;
        }
    }

    /// <param name="ended">See <see cref="AddLearning"/>. Can have more than at the last learning.</param>
    public TimeLeft GetTimeLeft(long ended)
    {
        var isFinishing = ended >= neededEpisodes;
        if (!IsKnown)
        {
            return isFinishing ? TimeLeft.NotKnown with { State = TimeLeftState.Finishing } : TimeLeft.NotKnown;
        }

        var secondsPerEpisode = windowTime.TotalSeconds / windowEpisodes;
        var missing = Math.Max(0, neededEpisodes - ended);
        return new TimeLeft(
            isFinishing ? TimeLeftState.Finishing : TimeLeftState.Known,
            isFinishing ? null : missing * secondsPerEpisode,
            waitingEpisodes == 0 ? null : (missing + waitingEpisodes) * secondsPerEpisode,
            windowEpisodes,
            window.Count,
            secondsPerEpisode);
    }
}
