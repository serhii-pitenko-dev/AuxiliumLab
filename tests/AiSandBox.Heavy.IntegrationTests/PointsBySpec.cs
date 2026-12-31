using AiSandBox.Api.Dtos;
using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Heavy.IntegrationTests;

/// <summary>What a learning of the scripted trainer reports.</summary>
internal sealed record LearningBySpec(bool IsHero, int Decisions, double? Randomness, double? Prediction);

/// <summary>
/// The points of a training a second time, from the text of spec 0019 (requirements 1 to 4) and spec 0021 (requirement 12). It keeps every episode and every
/// learning since the last cut and calculates all values of a point from these lists.
/// </summary>
internal sealed class PointsBySpec(bool heroLearns, bool enemiesLearn)
{
    private readonly List<EpisodeBySpec> episodes = [];
    private readonly List<LearningBySpec> learnings = [];
    private int stage;
    private int wantedEpisodes;

    /// <summary>Without the running time, which is 0 here.</summary>
    public List<TrainingPointDto> Points { get; } = [];

    /// <summary>Of messages with a learning after too few episodes, so that no point was made.</summary>
    public int Postponed { get; private set; }

    public void StartStage(int number, int episodesOfTheSettings)
    {
        Assert.IsEmpty(episodes);
        Assert.IsEmpty(learnings);
        (stage, wantedEpisodes) = (number, episodesOfTheSettings);
    }

    /// <summary>One message with the learnings that follow it. Returns whether a point ends with it.</summary>
    public bool Play(IEnumerable<EpisodeBySpec> ended, IReadOnlyList<LearningBySpec> learned, bool isLast)
    {
        episodes.AddRange(ended);
        learnings.AddRange(learned);
        var isEnough = episodes.Count * 100 >= wantedEpisodes;
        Postponed += !isLast && learned.Count > 0 && !isEnough ? 1 : 0;
        if (isLast ? episodes.Count + learnings.Count == 0 : learned.Count == 0 || !isEnough)
        {
            return false;
        }

        var before = Points.LastOrDefault();
        Points.Add(new TrainingPointDto
        {
            Number = Points.Count + 1,
            Stage = stage,
            RunningMilliseconds = 0,
            TotalEpisodes = (before?.TotalEpisodes ?? 0) + episodes.Count,
            TotalSteps = (before?.TotalSteps ?? 0) + episodes.Sum(episode => episode.HeroSteps),
            Episodes = episodes.Count,
            Exits = episodes.Count(episode => episode.Outcome == EpisodeOutcome.ExitReached),
            Catches = episodes.Count(episode => episode.Outcome == EpisodeOutcome.Caught),
            TurnLimits = episodes.Count(episode => episode.Outcome == EpisodeOutcome.TurnLimitReached),
            Steps = episodes.Sum(episode => episode.HeroSteps),
            Collisions = Sum(episodes),
            Sides =
            [
                .. heroLearns ? [CreateSide(ActorSides.Hero, true, [.. episodes.Select(episode => episode.HeroReward)])] : Array.Empty<TrainingPointSideDto>(),
                .. enemiesLearn
                    ? [CreateSide(
                        ActorSides.Enemy,
                        false,
                        [.. episodes.Where(episode => episode.Enemies > 0).Select(episode => episode.EnemyRewards / episode.Enemies)])]
                    : Array.Empty<TrainingPointSideDto>(),
            ],
        });
        episodes.Clear();
        learnings.Clear();
        return true;
    }

    public static CollisionSumsDto Sum(IEnumerable<EpisodeBySpec> episodes) => episodes
        .Select(episode => episode.Collisions)
        .Aggregate(new CollisionSumsDto(0, 0, 0, 0), (sum, next) => new CollisionSumsDto(
            sum.BlockedSteps + next.BlockedSteps,
            sum.WalkedIntoEnemy + next.WalkedIntoEnemy,
            sum.EnemySteps + next.EnemySteps,
            sum.EnemyStepsBlockedByEnemy + next.EnemyStepsBlockedByEnemy));

    public static void AssertEqual(IReadOnlyList<TrainingPointDto> expected, IReadOnlyList<TrainingPointDto> actual)
    {
        Assert.HasCount(expected.Count, actual);
        var time = 0L;
        foreach (var (point, other) in expected.Zip(actual))
        {
            var place = $"Point {point.Number}";
            Assert.AreEqual(point, other with { RunningMilliseconds = 0 }, new WithoutSides(), place);
            Assert.IsGreaterThanOrEqualTo(time, other.RunningMilliseconds, place);
            time = other.RunningMilliseconds;
            Assert.AreSequenceEqual(point.Sides.Select(side => (side.Side, side.RewardEpisodes)), other.Sides.Select(side => (side.Side, side.RewardEpisodes)), place);
            foreach (var (side, otherSide) in point.Sides.Zip(other.Sides))
            {
                // Host adds up the rewards as they go to the trainer, with 32 bits.
                Assert.AreEqual(side.RewardSum, otherSide.RewardSum, 0.001, place);
                AssertFigure(side.Randomness, otherSide.Randomness, place);
                AssertFigure(side.Prediction, otherSide.Prediction, place);
            }
        }
    }

    private static void AssertFigure(double? expected, double? actual, string place)
    {
        Assert.AreEqual(expected is null, actual is null, place);
        Assert.AreEqual(expected ?? 0, actual ?? 0, 1e-9, place);
    }

    private TrainingPointSideDto CreateSide(string side, bool isHero, IReadOnlyList<double> rewards)
    {
        var own = learnings.Where(learning => learning.IsHero == isHero).ToList();
        return new TrainingPointSideDto(
            side, rewards.Sum(), rewards.Count, GetMean(learning => learning.Randomness), GetMean(learning => learning.Prediction));

        double? GetMean(Func<LearningBySpec, double?> getValue)
        {
            var given = own.Where(learning => getValue(learning) is not null).ToList();
            return given.Count == 0
                ? null
                : given.Sum(learning => getValue(learning)!.Value * learning.Decisions) / given.Sum(learning => learning.Decisions);
        }
    }

    /// <summary>A record compares its lists by reference.</summary>
    private sealed class WithoutSides : IEqualityComparer<TrainingPointDto>
    {
        public bool Equals(TrainingPointDto? x, TrainingPointDto? y) =>
            x is not null && y is not null && x with { Sides = y.Sides } == y;

        public int GetHashCode(TrainingPointDto obj) => obj.Number;
    }
}
