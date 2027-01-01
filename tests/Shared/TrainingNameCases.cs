using System.Globalization;
using AiSandBox.SharedKernel;

namespace AiSandBox.Tests.Shared;

/// <summary>
/// The settings of a training and the automatic name that they give (spec 0021, requirement 7). Host and the form each make the
/// name, so both are tested with these cases.
/// </summary>
/// <param name="Learns">The name of the mode.</param>
/// <param name="Stages">The sizes of the maps, for example <c>10x10 30x20=4</c>: the second has the typed number 4.</param>
/// <param name="Name">Without the number of the training.</param>
internal sealed record TrainingNameCase(
    string Learns,
    string Stages,
    int BlockSharePercent,
    int HeroRadius,
    int HeroSpeed,
    decimal Enemies,
    int EnemyRadius,
    int EnemySpeed,
    string Name,
    EnemyWay Way = EnemyWay.FixedNumber)
{
    /// <summary>The longest text that a name can have without its number, in every way to set the enemies.</summary>
    public const int MaxLength = 39;

    public static IReadOnlyList<TrainingNameCase> All { get; } =
    [
        new("Hero", "10x10 20x20 30x30", 20, 5, 3, 0, 5, 2, "PPO 30x30 b20 r5 s3"),
        new("Hero", "30x30", 20, 5, 3, 3, 6, 2, "PPO hero 30x30 b20 r5 s3 e3"),
        new("Hero", "10x50 50x10 20x20", 0, 10, 1, 1, 1, 10, "PPO hero 10x50 b0 r10 s1 e1"),
        new("Enemies", "20x20", 20, 7, 3, 2, 6, 4, "PPO enemies 20x20 b20 r6 s4 e2"),
        new("BothInTurns", "20x20", 20, 7, 3, 2, 6, 4, "PPO both 20x20 b20 r7 s3 e2"),
        new("BothAtOnce", "20x20", 20, 7, 3, 2, 6, 4, "PPO both 20x20 b20 r7 s3 e2"),
        new("Enemies", "150x100", 50, 10, 10, 50, 10, 10, "PPO enemies 150x100 b50 r10 s10 e50"),
        new("Hero", "30x30", 20, 5, 3, 3, 6, 2, "PPO hero 30x30 b20 r5 s3 e3%", EnemyWay.PercentOfCells),
        new("Hero", "30x30", 20, 5, 3, 3, 6, 2, "PPO hero 30x30 b20 r5 s3 e3a", EnemyWay.Per10x10ByArea),
        new("BothInTurns", "30x30", 20, 5, 3, 1.50m, 6, 2, "PPO both 30x30 b20 r5 s3 e1.5s", EnemyWay.Per10x10BySide),
        new("Hero", "30x30", 20, 5, 3, 0, 5, 2, "PPO 30x30 b20 r5 s3", EnemyWay.Per10x10BySide),
        new("Enemies", "10x10", 50, 10, 10, 27.49m, 10, 10, "PPO enemies 10x10 b50 r10 s10 e27.49%", EnemyWay.PercentOfCells),
        new("Hero", "10x10 20x20=6 30x30", 20, 5, 3, 3, 6, 2, "PPO hero 30x30 b20 r5 s3 e3sm", EnemyWay.Per10x10BySide),
        new("BothAtOnce", "10x10=3 20x20=4", 20, 7, 3, 3, 6, 4, "PPO both 20x20 b20 r7 s3 e3m"),
    ];

    /// <summary><see cref="Stages"/> as numbers.</summary>
    public IReadOnlyList<(int Width, int Height)> Sizes =>
    [
        .. Stages.Split(' ').Select(stage => stage.Split('=')[0].Split('x').Select(int.Parse).ToArray())
            .Select(size => (size[0], size[1])),
    ];

    /// <summary>The typed numbers of enemies of <see cref="Stages"/>, null where there is none.</summary>
    public IReadOnlyList<int?> TypedEnemies =>
        [.. Stages.Split(' ').Select(stage => stage.Split('=') is [_, var typed] ? int.Parse(typed, CultureInfo.InvariantCulture) : (int?)null)];

    /// <summary>One text per case, for the rows of a test: a public method cannot have this type as a parameter.</summary>
    public static IEnumerable<string> Keys => All.Select(item => item.ToString());

    public static TrainingNameCase Get(string key) => All.Single(item => item.ToString() == key);

    public override string ToString() => $"{Learns}, {Way}: {Name}";
}

/// <summary>
/// The automatic name of an experiment (spec 0022, requirement 10). As with the trainings, Host and the form are tested with the
/// same cases. All names are written by hand.
/// </summary>
/// <param name="Training">The settings of variant 1 and the stages of all.</param>
/// <param name="Varying">The names of the settings that vary, separated by a space.</param>
/// <param name="Text">What the form shows: without the number and never shortened.</param>
/// <param name="Id">Of the experiment.</param>
/// <param name="Name">What Host saves.</param>
internal sealed record ExperimentNameCase(TrainingNameCase Training, string Varying, string Text, long Id, string Name)
{
    public const int MaxLength = 46;

    private static readonly TrainingNameCase Hero = new("Hero", "10x10 30x30=6", 20, 5, 3, 3, 6, 2, "PPO hero 30x30 b20 r5 s3 e3m");

    private static readonly TrainingNameCase Enemies = new("Enemies", "20x20", 20, 7, 3, 2, 6, 4, "PPO enemies 20x20 b20 r6 s4 e2");

    private static readonly TrainingNameCase Both = new("BothInTurns", "20x20", 20, 7, 3, 2, 6, 4, "PPO both 20x20 b20 r7 s3 e2");

    private static readonly TrainingNameCase Alone = new("Hero", "30x30", 20, 5, 3, 0, 5, 2, "PPO 30x30 b20 r5 s3");

    private static readonly TrainingNameCase Longest = new(
        "Enemies", "150x100=50", 50, 10, 10, 27.49m, 10, 10, "PPO enemies 150x100 b50 r10 s10 e27.49%m", EnemyWay.PercentOfCells);

    public static IReadOnlyList<ExperimentNameCase> All { get; } =
    [
        new(Alone, "ExitReward", "PPO 30x30 b20 r5 s3", 1, "PPO 30x30 b20 r5 s3 #1"),
        new(Alone, "BlockSharePercent VisionRadius ActorSpeed", "PPO 30x30", 12, "PPO 30x30 #12"),
        new(Hero, "ExitReward WallPenalty EnemyDistance", "PPO hero 30x30 b20 r5 s3 e3m", 12, "PPO hero 30x30 b20 r5 s3 e3m #12"),
        new(Hero, "EnemyValue", "PPO hero 30x30 b20 r5 s3", 12, "PPO hero 30x30 b20 r5 s3 #12"),
        new(Hero, "BlockSharePercent", "PPO hero 30x30 r5 s3 e3m", 12, "PPO hero 30x30 r5 s3 e3m #12"),
        new(Hero, "VisionRadius", "PPO hero 30x30 b20 s3 e3m", 12, "PPO hero 30x30 b20 s3 e3m #12"),
        new(Hero, "ActorSpeed", "PPO hero 30x30 b20 r5 e3m", 12, "PPO hero 30x30 b20 r5 e3m #12"),
        new(Hero, "EnemySpeed EnemyVisionRadius", "PPO hero 30x30 b20 r5 s3 e3m", 12, "PPO hero 30x30 b20 r5 s3 e3m #12"),
        new(Enemies, "EnemySpeed", "PPO enemies 20x20 b20 r6 e2", 12, "PPO enemies 20x20 b20 r6 e2 #12"),
        new(Enemies, "EnemyVisionRadius", "PPO enemies 20x20 b20 s4 e2", 12, "PPO enemies 20x20 b20 s4 e2 #12"),
        new(Enemies, "ActorSpeed VisionRadius", "PPO enemies 20x20 b20 r6 s4 e2", 12, "PPO enemies 20x20 b20 r6 s4 e2 #12"),
        new(Both, "VisionRadius EnemySpeed", "PPO both 20x20 b20 s3 e2", 12, "PPO both 20x20 b20 s3 e2 #12"),
        new(Longest, "EnemyPenalty", Longest.Name, 9_999, "PPO enemies 150x100 b50 r10 s10 e27.49%m #9999"),
        new(Longest, "EnemyPenalty", Longest.Name, 10_000, "PPO enemies 150x100 b50 r10 s10 #10000"),
        new(Longest, "EnemyPenalty", Longest.Name, 1_234_567, "PPO enemies 150x100 b50 r10 s10 #1234567"),
        new(Longest, "EnemyPenalty", Longest.Name, 1_234_567_890_123_456_789, "PPO enemies 150x100 b50 #1234567890123456789"),
    ];

    /// <summary>As in <see cref="TrainingNameCase.Keys"/>.</summary>
    public static IEnumerable<string> Keys => All.Select(item => item.ToString());

    public static ExperimentNameCase Get(string key) => All.Single(item => item.ToString() == key);

    public override string ToString() => $"{Training.Learns}, {Varying}: {Name}";
}
