using AiSandBox.Simulation.Contracts;
using Microsoft.Extensions.DependencyInjection;

namespace AiSandBox.Host.UnitTests;

[TestClass]
public sealed class OptionsApiTests
{
    public required TestContext TestContext { get; init; }

    /// <summary>
    /// Written out on purpose: these are the numbers of the specs 0004, 0007, 0008, 0009 and 0012. That the validators use the same ones
    /// is checked by the tests of the requests, which try both sides of every limit.
    /// </summary>
    [TestMethod]
    [DataRow(SeriesApi.Processors, 4, DisplayName = "The configured 12 threads are too many")]
    [DataRow(32, 12)]
    public async Task OptionsHaveEveryLimitAndDefaultWithoutADatabase(int processors, int threads)
    {
        await using var host = new SeriesApi(services => services.AddSingleton(new ProcessorCount(processors)));

        var text = await host.GetAsync("/api/options", TestContext.CancellationToken);

        var expected = $$$"""
            {"processors":{{{processors}}},"brains":["Random","GoRight"],"defaultBrain":"Random",
            "episodes":{"min":1,"max":1000000,"default":null},
            "width":{"min":2,"max":100,"default":10},
            "height":{"min":1,"max":100,"default":10},
            "blockSharePercent":{"min":0,"max":50,"default":20},
            "maxTurns":{"min":1,"max":10000,"default":200},
            "actorSpeed":{"min":1,"max":10,"default":3},
            "visionRadius":{"min":-1,"max":100,"default":5},
            "threads":{"min":1,"max":{{{processors}}},"default":{{{threads}}}},
            "recording":{"outcomes":["ExitReached","TurnLimitReached"],
            "steps":{"min":1,"max":100000,"default":null},
            "path":{"min":1,"max":100000,"default":null},"pathDecimals":2,
            "maximum":{"min":1,"max":1000,"default":100}
            }}
            """;
        Assert.AreEqual(expected.ReplaceLineEndings(""), text);
    }
}
