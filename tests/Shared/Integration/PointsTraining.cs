using System.Net;
using System.Text.Json;
using AiSandBox.Api.Dtos;
using Aisandbox.Training.V1;

namespace AiSandBox.IntegrationTests;

/// <summary>
/// A training in which everybody only stays, so all episodes are alike and the points of a stage are written here by hand.
/// </summary>
internal static class PointsTraining
{
    /// <summary>
    /// Two enemies and the hero, 20 turns: an episode has 60 messages, and 8 end together. The stages need 100 episodes, so each
    /// ends after 780 messages with 104. Learnings after 190, 380 and 600 messages: 24, 48 and 80 episodes have ended then. A
    /// point needs 1 episode. Whoever only stays gets the whole penalty: -0.5 for the hero, -0.25 for each enemy.
    /// </summary>
    private static readonly string[] JointPoints =
    [
        "1/1: 24 480, 24 0 0 24 480, Hero -12 24 0 -, Enemy -6 24 - -",
        "2/1: 48 960, 24 0 0 24 480, Hero -12 24 - -, Enemy -6 24 - -3",
        "3/1: 80 1600, 32 0 0 32 640, Hero -16 32 0.5 0, Enemy -8 32 1 -",
        "4/1: 104 2080, 24 0 0 24 480, Hero -12 24 - -, Enemy -6 24 - -",
    ];

    /// <summary>
    /// Without enemies: 64 turns are 64 messages, and a rollout has 2,048, so 256 episodes. The stages need 1,000, so 4 rollouts.
    /// The trainer learns after each.
    /// </summary>
    private static readonly string[] HeroPoints =
    [
        "1/1: 256 16384, 256 0 0 256 16384, Hero -128 256 0 -",
        "2/1: 512 32768, 256 0 0 256 16384, Hero -128 256 - -3",
        "3/1: 768 49152, 256 0 0 256 16384, Hero -128 256 0.5 0",
        "4/1: 1024 65536, 256 0 0 256 16384, Hero -128 256 1 -",
    ];

    private static readonly byte[] JointModel = ReadModel("model-v2-r3.onnx");
    private static readonly byte[] HeroModel = ReadModel("model-r3.onnx");

    private static byte[] ReadModel(string name) => File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", name));

    public static string[] GetRecord(bool isJoint) => isJoint ? JointPoints : HeroPoints;

    /// <summary>Everybody stays. The learnings are those of the two records above, in every stage the same.</summary>
    /// <param name="insteadOf">
    /// From the stage and the number of the step in it, from 1, to what is done instead of an answer. Null: the usual one.
    /// </param>
    /// <param name="goesOn">The usual answer follows.</param>
    public static Task<ScriptedTrainer> StartTrainerAsync(
        bool isJoint, Func<(int Stage, int Step), Func<ScriptedCall, Task>?>? insteadOf = null, bool goesOn = false) =>
        ScriptedTrainer.StartAsync(call =>
        {
            var (stage, step) = (0, 0);
            Dictionary<Side, Learned> learned = [];
            call.CountsLearnings = false;
            call.GetLearned = side => learned[side];
            return call.PlayAsync(isJoint ? JointModel : HeroModel, (_, _) => 5, async message =>
            {
                if (message.Step is null)
                {
                    (stage, step) = message.StartStage is null ? (stage, step) : (stage + 1, 0);
                    return false;
                }

                learned = isJoint ? GetJointLearnings(++step) : GetHeroLearning(++step);
                foreach (var side in learned.Keys)
                {
                    call.Learnings[side]++;
                }

                if (insteadOf?.Invoke((stage, step)) is not { } action)
                {
                    return false;
                }

                await action(call);
                return !goesOn;
            });
        });

    private static Dictionary<Side, Learned> GetJointLearnings(int step) => step switch
    {
        190 => new() { [Side.Hero] = new Learned { Decisions = 100, Randomness = 0 } },
        380 => new() { [Side.Enemy] = new Learned { Decisions = 100, Prediction = -3 } },
        600 => new()
        {
            [Side.Hero] = new Learned { Decisions = 100, Randomness = 0.5, Prediction = 0 },
            [Side.Enemy] = new Learned { Decisions = 100, Randomness = 1 },
        },
        _ => [],
    };

    private static Dictionary<Side, Learned> GetHeroLearning(int step) => (step / 2048, step % 2048) switch
    {
        (1, 0) => new() { [Side.Hero] = new Learned { Decisions = 100, Randomness = 0 } },
        (2, 0) => new() { [Side.Hero] = new Learned { Decisions = 100, Prediction = -3 } },
        (3, 0) => new() { [Side.Hero] = new Learned { Decisions = 100, Randomness = 0.5, Prediction = 0 } },
        (4, 0) => new() { [Side.Hero] = new Learned { Decisions = 100, Randomness = 1 } },
        _ => [],
    };

    public static async Task<long> StartTrainingAsync(SeriesScenario scenario, bool isJoint, int stages)
    {
        var (status, text, _) = await scenario.PostAsync("/trainings", new StartTrainingDto
        {
            Learns = isJoint ? "BothAtOnce" : "Hero",
            Seed = 5,
            BlockSharePercent = 0,
            ActorSpeed = 1,
            VisionRadius = 3,
            Penalty = -0.5m,
            Enemies = isJoint ? new EnemySettingsDto { Count = 2, Distance = 2, Speed = 1, VisionRadius = 3 } : new EnemySettingsDto { Count = 0 },
            EnemyRewards = isJoint ? new EnemyRewardsDto { Penalty = -0.25m } : null,
            Stages =
            [
                .. Enumerable.Repeat(
                    new StartTrainingStageDto
                    {
                        Width = 10, Height = 10, Episodes = isJoint ? 100 : 1000, MaxTurns = isJoint ? 20 : 64,
                    },
                    stages),
            ],
        });
        Assert.AreEqual(HttpStatusCode.Created, status, text);
        return JsonElement.Parse(text).GetProperty("id").GetInt64();
    }

    public static async Task<TrainingDto> WaitForEndAsync(SeriesScenario scenario, long id, CancellationToken cancellationToken)
    {
        TrainingDto training = null!;
        await SeriesHost.WaitUntilAsync(
            async () =>
            {
                training = await scenario.ReadAsync<TrainingDto>($"/trainings/{id}");
                return (training.Ended is not null, $"Last seen: {training}");
            },
            cancellationToken);
        return training;
    }

    /// <summary>Number/stage: the place, the counts, and of every side the rewards with their episodes and the two figures.</summary>
    public static async Task<string[]> ReadPointsAsync(SeriesScenario scenario, long id, int after = 0) =>
    [
        .. (await scenario.ReadAsync<TrainingPointDto[]>($"/trainings/{id}/points?after={after}")).Select(point => FormattableString.Invariant(
            $"{point.Number}/{point.Stage}: {point.TotalEpisodes} {point.TotalSteps}, {point.Episodes} {point.Exits} {point.Catches} {point.TurnLimits} {point.Steps}, ")
            + string.Join(", ", point.Sides.Select(side => FormattableString.Invariant(
                $"{side.Side} {Math.Round(side.RewardSum, 3)} {side.RewardEpisodes} {Show(side.Randomness)} {Show(side.Prediction)}")))),
    ];

    private static string Show(double? value) => value is { } given ? FormattableString.Invariant($"{given}") : "-";
}
