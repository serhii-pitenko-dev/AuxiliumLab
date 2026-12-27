using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.Domain;

/// <summary>
/// Adds up what happens in one training and decides when a <see cref="TrainingPoint"/> is made of it. The numbers and places go
/// on over the stages, a point never does. The caller gives it every ended episode before the message to the trainer in which
/// the episode ended.
/// </summary>
/// <param name="trainingId">Of the points.</param>
/// <param name="sides">Those that learn.</param>
internal sealed class PointRecorder(long trainingId, IReadOnlyList<ActorSide> sides)
{
    /// <summary>About so many points has a stage at most: each needs this part of its episodes.</summary>
    private const int PointsPerStage = 100;

    private readonly Dictionary<ActorSide, SumsOfSide> sums = sides.ToDictionary(side => side, _ => new SumsOfSide());

    private int stage;
    private long neededEpisodes;

    private int lastNumber;
    private long totalEpisodes;
    private long totalSteps;

    // Since the last point, or since the start of the stage.
    private long exits;
    private long catches;
    private long turnLimits;
    private long steps;
    private CollisionSums collisions = CollisionSums.Zero;
    private bool hasLearned;

    private long Episodes => exits + catches + turnLimits;

    /// <param name="number">Of the stage.</param>
    /// <param name="episodes">Those of its settings.</param>
    public void StartStage(int number, int episodes)
    {
        stage = number;
        neededEpisodes = (episodes + PointsPerStage - 1) / PointsPerStage;
        Reset();
    }

    /// <param name="result">Of the ended episode.</param>
    /// <param name="rewards">What each side that learns has earned in the whole episode. Without a side that was not placed.</param>
    public void AddEpisode(EpisodeResult result, IReadOnlyDictionary<ActorSide, double> rewards)
    {
        switch (result.Outcome)
        {
            case EpisodeOutcome.ExitReached:
                exits++;
                break;
            case EpisodeOutcome.Caught:
                catches++;
                break;
            case EpisodeOutcome.TurnLimitReached:
                turnLimits++;
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(result), result.Outcome, "Unknown outcome.");
        }

        steps += result.Steps;
        collisions += CollisionSums.Of(result);
        totalEpisodes++;
        totalSteps += result.Steps;
        foreach (var (side, reward) in rewards)
        {
            sums[side].AddReward(reward);
        }
    }

    /// <summary>After the answer to a message. Returns a point when a side has learned and enough episodes have ended.</summary>
    /// <param name="learned">The sides that have learned with this message.</param>
    /// <param name="runningTime">Of the training until now.</param>
    public TrainingPoint? EndMessage(IReadOnlyDictionary<ActorSide, LearningFigures> learned, TimeSpan runningTime)
    {
        AddLearnings(learned);
        return learned.Count > 0 && Episodes >= neededEpisodes ? Cut(runningTime) : null;
    }

    /// <summary>After the answer to the last message of the stage. Returns a point of the rest, null when there is none.</summary>
    public TrainingPoint? EndStage(IReadOnlyDictionary<ActorSide, LearningFigures> learned, TimeSpan runningTime)
    {
        AddLearnings(learned);
        return hasLearned || Episodes > 0 ? Cut(runningTime) : null;
    }

    private void AddLearnings(IReadOnlyDictionary<ActorSide, LearningFigures> learned)
    {
        foreach (var (side, figures) in learned)
        {
            hasLearned = true;
            sums[side].AddLearning(figures);
        }
    }

    private TrainingPoint Cut(TimeSpan runningTime)
    {
        var point = new TrainingPoint
        {
            TrainingId = trainingId,
            Number = ++lastNumber,
            Stage = stage,
            RunningMilliseconds = runningTime.Ticks / TimeSpan.TicksPerMillisecond,
            TotalEpisodes = totalEpisodes,
            TotalSteps = totalSteps,
            Episodes = Episodes,
            Exits = exits,
            Catches = catches,
            TurnLimits = turnLimits,
            Steps = steps,
            Collisions = collisions,
            Hero = sums.GetValueOrDefault(ActorSide.Hero)?.ToPoint(),
            Enemies = sums.GetValueOrDefault(ActorSide.Enemy)?.ToPoint(),
        };
        Reset();
        return point;
    }

    private void Reset()
    {
        (exits, catches, turnLimits, steps, hasLearned) = (0, 0, 0, 0, false);
        collisions = CollisionSums.Zero;
        foreach (var side in sides)
        {
            sums[side] = new SumsOfSide();
        }
    }

    private sealed class SumsOfSide
    {
        private double rewards;
        private long rewardEpisodes;
        private WeightedSum randomness;
        private WeightedSum prediction;

        public void AddReward(double reward)
        {
            rewards += reward;
            rewardEpisodes++;
        }

        public void AddLearning(LearningFigures figures)
        {
            randomness = randomness.Add(figures.Randomness, figures.Decisions);
            prediction = prediction.Add(figures.Prediction, figures.Decisions);
        }

        public PointOfSide ToPoint() => new(rewards, rewardEpisodes, randomness.Mean, prediction.Mean);
    }

    private readonly record struct WeightedSum(double Sum, long Weight)
    {
        /// <summary>Null when there was no value.</summary>
        public double? Mean => Weight == 0 ? null : Sum / Weight;

        /// <summary>A missing value is left out together with its weight.</summary>
        public WeightedSum Add(double? value, int weight) =>
            value is { } given ? new WeightedSum(Sum + (given * weight), Weight + weight) : this;
    }
}
