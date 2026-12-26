using System.Security.Cryptography;
using System.Text;
using AiSandBox.Simulation.Contracts;
using Microsoft.Extensions.DependencyInjection;

namespace AiSandBox.Host.UnitTests;

/// <summary>
/// Spec 0014, AC-1: without enemies the maps, steps and results of the seeds 1 to 1,000 are those of before, and enemies
/// change nothing else on a map. <c>episodes-before-enemies.txt</c> was written by the code of commit 45d8f51, the last one
/// before that feature: <see cref="GetLineAsync"/> ran in its test project. It is never written again from newer code.
/// </summary>
[TestClass]
public sealed class EpisodesWithoutEnemiesTests
{
    private const int Seeds = 1000;

    private static readonly int[] Radii = [5, 0, 1, -1, 2];

    private static string[] stored = null!;

    public required TestContext TestContext { get; init; }

    [ClassInitialize]
    public static void ReadStoredLines(TestContext context)
    {
        stored = File.ReadAllLines(Path.Combine(AppContext.BaseDirectory, "Fixtures", "episodes-before-enemies.txt"));
        Assert.HasCount(Seeds, stored);
        Assert.HasCount(Seeds, stored.Select(line => line.Split(' ')[1]).ToHashSet());
    }

    [TestMethod]
    public async Task MapsStepsAndResultsAreThoseOfBefore()
    {
        await using var factory = new HostFactory();
        var runner = factory.Services.GetRequiredService<IEpisodeRunner>();
        for (var seed = 1; seed <= Seeds; seed++)
        {
            Assert.AreEqual(stored[seed - 1], await GetLineAsync(runner, seed));
        }
    }

    [TestMethod]
    public async Task EnemiesChangeNothingElseOnTheMapAndMoreOfThemNotTheFirstOnes()
    {
        await using var factory = new HostFactory();
        var runner = factory.Services.GetRequiredService<IEpisodeRunner>();
        var full = 0;
        for (var seed = 1; seed <= Seeds; seed++)
        {
            var all = await GetEnemiesAsync(seed, 50);
            full += all.Length == 50 ? 1 : 0;
            foreach (var count in new[] { 1, 3 })
            {
                Assert.AreSequenceEqual(all.Take(count), await GetEnemiesAsync(seed, count), $"Seed {seed}, {count} enemies");
            }
        }

        TestContext.WriteLine($"{full} maps have room for 50 enemies");

        async Task<GridObjectState[]> GetEnemiesAsync(int seed, int count)
        {
            var listener = new Listener();
            await runner.RunAsync(
                new EpisodeSetup { Seed = seed, Map = new MapSettings { EnemyCount = count }, MaxTurns = 1 },
                listener,
                TestContext.CancellationToken);
            var state = listener.InitialState!;
            var others = state.Objects.Where(item => item.Kind != GridObjectKind.Enemy).ToArray();
            Assert.AreEqual(
                stored[seed - 1].Split(' ')[1],
                GetHash(DescribeMap(state with { Objects = others })),
                $"Seed {seed}, {count} enemies");
            return [.. state.Objects.Where(item => item.Kind == GridObjectKind.Enemy)];
        }
    }

    /// <summary>
    /// The seed, the hash of its map with the default settings, and the hashes of the episodes of both brains on it and on a
    /// map of another size.
    /// </summary>
    private static async Task<string> GetLineAsync(IEpisodeRunner runner, int seed)
    {
        MapSettings[] maps =
        [
            new(), new() { Width = 2 + (seed % 29), Height = 1 + (7 * seed % 30), BlockSharePercent = seed % 51 },
        ];
        var hashes = new List<string>();
        foreach (var map in maps)
        {
            foreach (var brain in new[] { BrainKind.Random, BrainKind.GoRight })
            {
                var listener = new Listener();
                var result = await runner.RunAsync(
                    new EpisodeSetup { Seed = seed, Map = map, ActorBrain = brain, VisionRadius = Radii[seed % Radii.Length] },
                    listener,
                    CancellationToken.None);
                var start = DescribeMap(listener.InitialState!);
                if (hashes.Count == 0)
                {
                    hashes.Add(GetHash(start));
                }

                hashes.Add(GetHash(
                    $"{start}\n{listener.Steps}{result.Outcome} {result.Turns} {result.Steps} {result.BlockedSteps} {result.ShortestPath}"));
            }
        }

        return $"{seed} {string.Join(' ', hashes)}";
    }

    /// <summary>The size and all objects in the order in which the program gives them.</summary>
    private static string DescribeMap(WorldState state) => $"{state.Width}x{state.Height}" + string.Concat(state.Objects.Select(
        item => $";{item.Kind} {item.Id} {item.Position.X} {item.Position.Y}"));

    /// <summary>The first 16 digits of SHA-256.</summary>
    private static string GetHash(string text) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)))[..16];

    private sealed class Listener : IEpisodeListener
    {
        public WorldState? InitialState { get; private set; }

        public StringBuilder Steps { get; } = new();

        public ValueTask OnStartedAsync(WorldState initialState)
        {
            InitialState = initialState;
            return ValueTask.CompletedTask;
        }

        public ValueTask OnStepAsync(EpisodeStep episodeStep)
        {
            Steps.Append(null, $"{episodeStep.Number} {episodeStep.Turn} {episodeStep.ActorId.Value} {episodeStep.Action} {episodeStep.Result}");
            foreach (var change in episodeStep.Changes)
            {
                Steps.Append(null, $" {change.ObjectId} {change.Position.X} {change.Position.Y}");
            }

            Steps.Append('\n');
            return ValueTask.CompletedTask;
        }
    }
}
