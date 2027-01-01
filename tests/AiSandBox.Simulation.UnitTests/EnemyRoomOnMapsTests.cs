using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using AiSandBox.SharedKernel;
using AiSandBox.Simulation.Contracts;
using AiSandBox.Simulation.Domain;

namespace AiSandBox.Simulation.UnitTests;

/// <summary>
/// Spec 0023, AC-8 and AC-10: the formula of the room against the code that places the enemies, and the maps and proposals of
/// before. The stored hashes and proposals were written by the code of commit 61cff9b, the last one before that feature. They are
/// never written again from newer code.
/// </summary>
[TestClass]
public sealed class EnemyRoomOnMapsTests
{
    public required TestContext TestContext { get; init; }

    /// <summary>Calls the real search for the cells, because a map shows only how many of them were taken.</summary>
    [TestMethod]
    public void FormulaIsTheLeastThatThePlacementFinds()
    {
        var find = typeof(MapGenerator).GetMethod("FindEnemyCells", BindingFlags.NonPublic | BindingFlags.Static)!
            .CreateDelegate<Func<GridSize, Position, List<GridObjectState>, int, int[]>>();
        var checkedSetups = 0;
        for (var width = 2; width <= 12; width++)
        {
            for (var height = 1; height <= 12; height++)
            {
                for (var distance = 1; distance <= 14; distance++)
                {
                    var least = int.MaxValue;
                    for (var heroRow = 0; heroRow < height; heroRow++)
                    {
                        for (var exitRow = 0; exitRow < height; exitRow++)
                        {
                            var (hero, exit) = (new Position(0, heroRow), new Position(width - 1, exitRow));
                            List<GridObjectState> objects =
                                [new(GridObjectKind.Actor, 1, hero), new(GridObjectKind.Exit, 2, exit)];
                            least = Math.Min(least, find(new GridSize(width, height), hero, objects, distance).Length);
                        }
                    }

                    Assert.AreEqual(least, EnemyAmount.GetCells(width, height, distance), $"{width}x{height}, distance {distance}");
                    checkedSetups++;
                }
            }
        }

        Assert.AreEqual(11 * 12 * 14, checkedSetups);
    }

    /// <summary>Of the seeds 1 to 200, with blocks and enemies. On the crowded ones not all of them have room.</summary>
    [TestMethod]
    [DataRow(5, 5, 20, 8, 3, "4f1a88f89b83061210abec4ee5a37e94282bb078fa8b2752c398606261e6640b")]
    [DataRow(10, 10, 20, 5, 5, "a4e6f2eb71246f5f3a819c2f7771316f9d04682080ae075d67c877c72fbaee2c")]
    [DataRow(10, 10, 50, 50, 1, "9e87dc663615544c3e9253cf7300e926f9e852bece6d00619901ed71a6682fb8")]
    [DataRow(30, 12, 35, 15, 9, "a1af865e4032aa88fd1304cc7a86b30fefa5f12dca7b4d99c1ad138bc82a3b3b")]
    [DataRow(2, 10, 0, 9, 3, "071f17d9321f2a10b024aa1a9161a3cd5a866d2e3bb7957524ad8c5af5243acb")]
    public void MapsWithBlocksAndEnemiesAreThoseOfBefore(int width, int height, int share, int enemies, int distance, string expected)
    {
        var settings = new MapSettings
        {
            Width = width, Height = height, BlockSharePercent = share, EnemyCount = enemies, EnemyDistance = distance,
        };
        var text = new StringBuilder();
        for (var seed = 1; seed <= 200; seed++)
        {
            foreach (var item in MapGenerator.Generate(settings, seed).Objects)
            {
                text.Append(FormattableString.Invariant($"{item.Kind} {item.Id} {item.Position.X} {item.Position.Y};"));
            }

            text.Append('\n');
        }

        Assert.AreEqual(expected, Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text.ToString()))));
    }

    /// <summary>Width, height, episodes, turns and whether the stage has enemies.</summary>
    [TestMethod]
    [DataRow(10, 10, LearningMode.Hero, 0, "10x10 10000 200")]
    [DataRow(50, 10, LearningMode.Hero, 0, "13x10 10000 260, 25x10 10000 500, 38x10 10000 760, 50x10 10000 1000")]
    [DataRow(150, 100, LearningMode.Hero, 0, "38x25 10000 760, 75x50 10000 1500, 113x75 10000 2260, 150x100 10000 3000")]
    [DataRow(10, 10, LearningMode.Hero, 5, "10x10 3000 200, 10x10 10000 200 E")]
    [DataRow(50, 10, LearningMode.Hero, 5, "10x10 3000 200, 13x10 10000 260 E, 25x10 10000 500 E, 38x10 10000 760 E, 50x10 10000 1000 E")]
    [DataRow(150, 100, LearningMode.Hero, 5, "10x10 3000 200, 38x25 10000 760 E, 75x50 10000 1500 E, 113x75 10000 2260 E, 150x100 10000 3000 E")]
    [DataRow(10, 10, LearningMode.Enemies, 3, "10x10 30000 200 E")]
    [DataRow(50, 10, LearningMode.Enemies, 3, "13x10 30000 260 E, 25x10 30000 500 E, 38x10 30000 760 E, 50x10 30000 1000 E")]
    [DataRow(150, 100, LearningMode.BothInTurns, 3, "38x25 10000 760 E, 75x50 10000 1500 E, 113x75 10000 2260 E, 150x100 10000 3000 E")]
    public void ProposalsAreThoseOfBefore(int width, int height, LearningMode learns, int enemies, string expected) =>
        Assert.AreEqual(
            expected,
            string.Join(", ", ProposedStages.Create(width, height, TrainingDefaults.Get(learns, enemies)).Select(
                stage => $"{stage.Width}x{stage.Height} {stage.Episodes} {stage.MaxTurns}{(stage.WithEnemies ? " E" : "")}")));
}
