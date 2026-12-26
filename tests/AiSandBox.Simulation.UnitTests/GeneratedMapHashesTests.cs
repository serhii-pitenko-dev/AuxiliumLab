using System.Security.Cryptography;
using System.Text;
using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.UnitTests;

/// <summary>
/// Spec 0015, AC-2: the maps of old seeds, by their hashes. <c>generated-map-hashes.txt</c> was written by the code of commit
/// f3b0ef3, the last one before that feature: <see cref="GetLinesAsync"/> ran in its test project and wrote what it returned.
/// It is never written again from newer code: a line that differs means that an old seed has another map now.
/// </summary>
[TestClass]
public sealed class GeneratedMapHashesTests
{
    private const int Seeds = 1000;

    private static readonly int[] Sides = [100, 30];
    private static readonly int[] Shares = [20, 50];

    public required TestContext TestContext { get; init; }

    [TestMethod]
    public async Task MapsOfOldSeedsAreUnchanged()
    {
        var stored = await File.ReadAllLinesAsync(
            Path.Combine(AppContext.BaseDirectory, "Fixtures", "generated-map-hashes.txt"), TestContext.CancellationToken);
        Assert.HasCount(4 * Seeds, stored);
        Assert.HasCount(4 * Seeds, stored.Select(line => line.Split(' ')[^1]).ToHashSet());

        var lines = await GetLinesAsync(TestContext.CancellationToken);

        foreach (var (expected, actual) in stored.Zip(lines))
        {
            Assert.AreEqual(expected, actual);
        }
    }

    /// <summary>Size, block share, seed and hash of every map.</summary>
    private static async Task<string[]> GetLinesAsync(CancellationToken cancellationToken)
    {
        (int Side, int Share, int Seed)[] maps =
        [
            .. from side in Sides
               from share in Shares
               from seed in Enumerable.Range(1, Seeds)
               select (side, share, seed),
        ];
        var lines = new string[maps.Length];
        await Parallel.ForAsync(0, maps.Length, cancellationToken, async (index, token) =>
        {
            var (side, share, seed) = maps[index];
            var state = await Episodes.GenerateAsync(
                new MapSettings { Width = side, Height = side, BlockSharePercent = share }, seed, token);
            lines[index] = $"{side}x{side} {share}% {seed} {GetHash(state)}";
        });
        return lines;
    }

    /// <summary>SHA-256 over the size and all objects in the order in which the program gives them.</summary>
    private static string GetHash(WorldState state)
    {
        var text = $"{state.Width}x{state.Height}" + string.Concat(state.Objects.Select(
            item => $";{item.Kind} {item.Id} {item.Position.X} {item.Position.Y}"));
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
    }
}
