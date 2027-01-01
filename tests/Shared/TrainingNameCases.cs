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
