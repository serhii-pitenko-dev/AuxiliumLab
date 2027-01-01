using System.Net;
using System.Text.Json;
using AiSandBox.SharedKernel;
using static AiSandBox.Host.UnitTests.SeriesApi;

namespace AiSandBox.Host.UnitTests;

/// <summary>The four ways to set the enemies in requests and answers (spec 0021, requirement 29), without a database.</summary>
[TestClass]
public sealed class EnemyWaysApiTests
{
    public required TestContext TestContext { get; init; }

    [TestMethod]
    [DataRow("""{"way":"Many","value":1}""", "enemies.way")]
    [DataRow("""{"way":"2","value":1}""", "enemies.way")]
    [DataRow("""{"way":"PercentOfCells"}""", "enemies.value")]
    [DataRow("""{"way":"PercentOfCells","value":null}""", "enemies.value")]
    [DataRow("""{"way":"FixedNumber"}""", "enemies.count")]
    [DataRow("""{"way":"PercentOfCells","value":1,"count":0}""", "enemies.count")]
    [DataRow("""{"way":"PercentOfCells","count":1}""", "enemies.count", "enemies.value")]
    [DataRow("""{"way":"FixedNumber","count":1,"value":0}""", "enemies.value")]
    [DataRow("""{"count":1,"value":1}""", "enemies.value")]
    [DataRow("""{"value":1}""", "enemies.value")]
    [DataRow("""{"way":"Per10x10ByArea","value":1.234}""", "enemies.value")]
    [DataRow("""{"way":"Per10x10ByArea","value":-0.01}""", "enemies.value")]
    [DataRow("""{"way":"Per10x10BySide","value":50.01}""", "enemies.value")]
    public async Task WrongSettingIsRefusedEverywhere(string enemies, params string[] fields)
    {
        await using var host = new SeriesApi();
        foreach (var (path, start) in new[]
        {
            ("/api/live-runs", ""), ("/api/series", "\"episodes\":1,"), ("/api/presets", "\"name\":\"x\","), ("/api/trainings", ""),
        })
        {
            await host.AssertInvalidAsync(
                HttpMethod.Post, path, Json($$"""{{{start}}"enemies":{{enemies}}}"""), fields, TestContext.CancellationToken);
        }

        Assert.IsNull(host.Commands.Started);
    }

    /// <summary>
    /// 2.02% of 50x50 are 51 enemies. Of Simulation, after the lookup of the request key: a series and a preset need the database
    /// before.
    /// </summary>
    [TestMethod]
    [DataRow("/api/live-runs", "\"width\":50,\"height\":50")]
    [DataRow("/api/trainings", "\"stages\":[{\"width\":10,\"height\":10},{\"width\":50,\"height\":50}]")]
    public async Task TooManyEnemiesAreRefusedWithTheLargestValue(string path, string start)
    {
        await using var host = new SeriesApi();

        using var response = await host.SendAsync(
            HttpMethod.Post,
            path,
            Json($$$"""{{{{start}}},"enemies":{"way":"PercentOfCells","value":2.02}}"""),
            TestContext.CancellationToken);

        var text = await response.Content.ReadAsStringAsync(TestContext.CancellationToken);
        Assert.AreEqual(HttpStatusCode.BadRequest, response.StatusCode, text);
        var error = JsonElement.Parse(text).GetProperty("errors").GetProperty("enemies.value").GetRawText();
        Assert.Contains("51 enemies", error);
        Assert.Contains("50x50", error);
        Assert.Contains("2.01.", error);
        if (path == "/api/trainings")
        {
            Assert.Contains("stage 2", error);
        }
    }

    [TestMethod]
    [DataRow("""{"way":"FixedNumber","count":0}""", "enemies.count", "enemies.way")]
    [DataRow("""{"way":"PercentOfCells","value":0}""", "enemies.value", "enemies.way")]
    public async Task ReadyMapHasItsOwnEnemies(string enemies, params string[] fields)
    {
        await using var host = new SeriesApi();
        await host.AssertInvalidAsync(
            HttpMethod.Post,
            "/api/series",
            Json($$"""{"episodes":1,"startFrom":{"seriesId":1,"episode":1,"step":0},"enemies":{{enemies}}}"""),
            fields,
            TestContext.CancellationToken);
    }

    [TestMethod]
    public async Task WayAndValueArePassedOn()
    {
        await using var host = new SeriesApi();
        foreach (var (enemies, expected) in new[]
        {
            ("""{"way":"percentofcells","value":2.01}""", new EnemyAmount(EnemyWay.PercentOfCells, 2.01m)),
            ("""{"way":"Per10x10BySide","value":0,"count":null}""", new EnemyAmount(EnemyWay.Per10x10BySide, 0)),
            ("""{"way":null,"count":4,"value":null}""", EnemyAmount.Fixed(4)),
        })
        {
            using var response = await host.SendAsync(
                HttpMethod.Post,
                "/api/series",
                Json($$"""{"episodes":1,"width":50,"height":50,"enemies":{{enemies}}}"""),
                TestContext.CancellationToken);
            Assert.AreEqual(HttpStatusCode.Created, response.StatusCode);
            Assert.AreEqual(expected, host.Commands.Started!.Settings.EnemyAmount);
        }
    }

    [TestMethod]
    [DataRow("enemyWay=PercentOfCells", "enemyValue")]
    [DataRow("enemyWay=PercentOfCells&enemyValue=1&enemyCount=0", "enemyCount")]
    [DataRow("enemyWay=Many", "enemyWay")]
    [DataRow("enemyWay=PercentOfCells&enemyValue=5.62", "enemyValue")]
    [DataRow("enemyCount=25&enemyDistance=29", "enemyCount")]
    [DataRow("enemyCount=1&enemyDistance=30&blockSharePercent=50", "enemyDistance")]
    [DataRow("enemyCount=1&blockSharePercent=51", "blockSharePercent")]
    public async Task ProposalIsRefusedForTheSameReasons(string query, string field)
    {
        await using var host = new SeriesApi();
        await host.AssertInvalidAsync(
            HttpMethod.Get,
            $"/api/trainings/proposed-stages?width=30&height=30&actorSpeed=3&{query}",
            null,
            [field],
            TestContext.CancellationToken);
    }

    [TestMethod]
    public async Task ProposalHasTheNumberOfEveryStage()
    {
        await using var host = new SeriesApi();
        var text = await host.GetAsync(
            "/api/trainings/proposed-stages?width=30&height=30&actorSpeed=3&learns=Enemies&enemyWay=Per10x10BySide&enemyValue=3",
            TestContext.CancellationToken);

        foreach (var stage in JsonElement.Parse(text).EnumerateArray())
        {
            var amount = new EnemyAmount(EnemyWay.Per10x10BySide, 3);
            Assert.AreEqual(
                amount.GetCount(stage.GetProperty("width").GetInt32(), stage.GetProperty("height").GetInt32()),
                stage.GetProperty("enemyCount").GetInt32());
        }

        Assert.EndsWith("\"enemyCount\":9}]", text);
    }
}
