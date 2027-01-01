using AiSandBox.Simulation.Contracts;
using Microsoft.Extensions.DependencyInjection;

namespace AiSandBox.Host.UnitTests;

[TestClass]
public sealed class OptionsApiTests
{
    public required TestContext TestContext { get; init; }

    /// <summary>
    /// Written out on purpose: these are the numbers of the specs 0004, 0007, 0008, 0009, 0012, 0013, 0015 and 0022. That the validators use the same ones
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
            {"processors":{{{processors}}},"brains":["Random","GoRight","TrainedModel"],"defaultBrain":"Random",
            "episodes":{"min":1,"max":1000000,"default":null},
            "width":{"min":2,"max":150,"default":10},
            "height":{"min":1,"max":100,"default":10},
            "blockSharePercent":{"min":0,"max":50,"default":20},
            "maxTurns":{"min":1,"max":10000,"default":200},
            "actorSpeed":{"min":1,"max":10,"default":3},
            "visionRadius":{"min":-1,"max":100,"default":5},
            "threads":{"min":1,"max":{{{processors}}},"default":{{{threads}}}},
            "enemies":{"ways":["FixedNumber","PercentOfCells","Per10x10ByArea","Per10x10BySide"],"count":{"min":0,"max":50,"default":0},
            "value":{"min":0,"max":50,"default":0},"valueDecimals":2,
            "distance":{"min":1,"max":100,"default":5},
            "speed":{"min":1,"max":10,"default":2},
            "visionRadius":{"min":-1,"max":100,"default":5},
            "brains":["Random","Chaser","TrainedModel"],"defaultBrain":"Chaser"},"maxEpisodeSteps":100000,
            "recording":{"outcomes":["ExitReached","TurnLimitReached","Caught"],
            "steps":{"min":1,"max":100000,"default":null},
            "path":{"min":1,"max":100000,"default":null},"pathDecimals":2,
            "maximum":{"min":1,"max":1000,"default":100}},
            "training":{"modes":[{"learns":"Hero","sides":["Hero"],"canHaveStagesWithoutEnemies":true,"episodes":10000,
            "withoutEnemies":{"learningsPerPhase":null,"brain":null,"enemyBrain":null,"exitReward":1,"caughtPenalty":null,"penalty":-1,"wallPenalty":0,"enemyRewards":null,"thresholdPercent":55,
            "varyingSettings":["BlockSharePercent","ActorSpeed","VisionRadius","ThresholdPercent","ExitReward","Penalty","WallPenalty"]},
            "withEnemies":{"learningsPerPhase":null,"brain":null,"enemyBrain":"Chaser","exitReward":1,"caughtPenalty":-1,"penalty":-1,"wallPenalty":0,"enemyRewards":null,"thresholdPercent":30,
            "varyingSettings":["BlockSharePercent","ActorSpeed","VisionRadius","ThresholdPercent","ExitReward","CaughtPenalty","Penalty","WallPenalty","EnemyValue","EnemyDistance","EnemySpeed","EnemyVisionRadius","EnemyBrain"]}},
            {"learns":"Enemies","sides":["Enemy"],"canHaveStagesWithoutEnemies":false,"episodes":30000,"withoutEnemies":null,
            "withEnemies":{"learningsPerPhase":null,"brain":"GoRight","enemyBrain":null,"exitReward":null,"caughtPenalty":null,"penalty":null,"wallPenalty":null,
            "enemyRewards":{"catchReward":1,"catchBonus":0.2,"exitPenalty":-1,"penalty":-1,"wallPenalty":0},"thresholdPercent":30,
            "varyingSettings":["BlockSharePercent","ActorSpeed","VisionRadius","ActorBrain","ThresholdPercent","EnemyValue","EnemyDistance","EnemySpeed","EnemyVisionRadius","EnemyCatchReward","EnemyCatchBonus","EnemyExitPenalty","EnemyPenalty","EnemyWallPenalty"]}},
            {"learns":"BothInTurns","sides":["Hero","Enemy"],"canHaveStagesWithoutEnemies":false,"episodes":10000,"withoutEnemies":null,
            "withEnemies":{"learningsPerPhase":3,"brain":null,"enemyBrain":null,"exitReward":1,"caughtPenalty":-1,"penalty":-1,"wallPenalty":0,
            "enemyRewards":{"catchReward":1,"catchBonus":0.2,"exitPenalty":-1,"penalty":-1,"wallPenalty":0},"thresholdPercent":null,
            "varyingSettings":["BlockSharePercent","ActorSpeed","VisionRadius","LearningsPerPhase","ExitReward","CaughtPenalty","Penalty","WallPenalty","EnemyValue","EnemyDistance","EnemySpeed","EnemyVisionRadius","EnemyCatchReward","EnemyCatchBonus","EnemyExitPenalty","EnemyPenalty","EnemyWallPenalty"]}},
            {"learns":"BothAtOnce","sides":["Hero","Enemy"],"canHaveStagesWithoutEnemies":false,"episodes":10000,"withoutEnemies":null,
            "withEnemies":{"learningsPerPhase":null,"brain":null,"enemyBrain":null,"exitReward":1,"caughtPenalty":-1,"penalty":-1,"wallPenalty":0,
            "enemyRewards":{"catchReward":1,"catchBonus":0.2,"exitPenalty":-1,"penalty":-1,"wallPenalty":0},"thresholdPercent":null,
            "varyingSettings":["BlockSharePercent","ActorSpeed","VisionRadius","ExitReward","CaughtPenalty","Penalty","WallPenalty","EnemyValue","EnemyDistance","EnemySpeed","EnemyVisionRadius","EnemyCatchReward","EnemyCatchBonus","EnemyExitPenalty","EnemyPenalty","EnemyWallPenalty"]}}],
            "learningsPerPhase":{"min":1,"max":100,"default":3},
            "width":{"min":2,"max":150,"default":null},"height":{"min":1,"max":100,"default":null},
            "proposalWidth":{"min":10,"max":150,"default":30},"proposalHeight":{"min":10,"max":100,"default":30},"stages":{"min":1,"max":10,"default":null},
            "blockSharePercent":{"min":0,"max":50,"default":20},
            "actorSpeed":{"min":1,"max":10,"default":3},
            "visionRadius":{"min":1,"max":10,"default":5},
            "exitReward":{"min":0.1,"max":100,"default":1},
            "penalty":{"min":-100,"max":0,"default":-1},"wallPenalty":{"min":-1,"max":0,"default":0},"catchBonus":{"min":0,"max":100,"default":0.2},"rewardDecimals":2,"wallPenaltyDecimals":4,
            "thresholdPercent":{"min":1,"max":100,"default":55},"thresholdPercentWithoutEnemies":80,"latestEpisodes":1000,
            "episodes":{"min":100,"max":1000000,"default":10000},
            "maxTurns":{"min":1,"max":10000,"default":null},"maxEpisodeSteps":20000,
            "rollout":{"episodesPerGame":3,"minStepsPerGame":2048,"steps":16384,"minGames":1,"maxGames":8,"gamesWithEnemies":8,"decisionsWithEnemies":8192},
            "maxNameLength":50,"variants":{"min":2,"max":10,"default":null},"maxExperimentNameLength":46
            }}
            """;
        Assert.AreEqual(expected.ReplaceLineEndings(""), text);
    }
}
