using System.Net;
using System.Text.Json;
using AiSandBox.Api.Dtos;
using AiSandBox.Simulation.Contracts;
using Microsoft.Extensions.DependencyInjection;
using static AiSandBox.Host.UnitTests.SeriesApi;

namespace AiSandBox.Host.UnitTests;

/// <summary>
/// Spec 0015, AC-1 and AC-6: the largest size everywhere, one more in each direction, and the stages of a training. Database
/// and trainer are off, so a 400 also shows that the request is checked before both are asked.
/// </summary>
[TestClass]
public sealed class LargerMapsApiTests
{
    private const string Trainings = "/api/trainings";
    private const string Largest = """{"width":150,"height":100}""";

    public required TestContext TestContext { get; init; }

    [TestMethod]
    [DataRow("/api/series", """{"episodes":1,SIZE}""", "", 151, 100, "width")]
    [DataRow("/api/series", """{"episodes":1,SIZE}""", "", 150, 101, "height")]
    [DataRow("/api/live-runs", "{SIZE}", "", 151, 100, "width")]
    [DataRow("/api/live-runs", "{SIZE}", "", 150, 101, "height")]
    [DataRow("/api/presets", """{"name":"x",SIZE}""", "", 151, 100, "width")]
    [DataRow("/api/presets", """{"name":"x",SIZE}""", "", 150, 101, "height")]
    [DataRow(Trainings, """{"stages":[{"width":10,"height":10},{SIZE}]}""", "stages[1].", 151, 100, "width")]
    [DataRow(Trainings, """{"stages":[{"width":10,"height":10},{SIZE}]}""", "stages[1].", 150, 101, "height")]
    public async Task OneMoreThanTheLargestSizeIsRejected(
        string path, string body, string place, int width, int height, string field)
    {
        var presets = new SavedPresets();
        await using var host = new SeriesApi(services => services.AddSingleton<ISavePreset>(presets));

        await host.AssertInvalidAsync(
            HttpMethod.Post,
            path,
            Json(body.Replace("SIZE", $"\"width\":{width},\"height\":{height}", StringComparison.Ordinal)),
            [place + field],
            TestContext.CancellationToken);

        Assert.IsNull(host.Commands.Started);
        Assert.IsNull(presets.Saved);
        using var current = await host.SendAsync(
            HttpMethod.Get, "/api/live-runs/current", null, TestContext.CancellationToken);
        Assert.AreEqual(HttpStatusCode.NoContent, current.StatusCode);
    }

    [TestMethod]
    public async Task LargestSizeIsAcceptedByASeriesAndAPreset()
    {
        var presets = new SavedPresets();
        await using var host = new SeriesApi(services => services.AddSingleton<ISavePreset>(presets));

        await AssertCreatedAsync(host, "/api/series", """{"episodes":1,"width":150,"height":100}""");
        Assert.AreEqual(new MapSettings { Width = 150, Height = 100 }, host.Commands.Started!.Settings.Map);
        await AssertCreatedAsync(host, "/api/presets", """{"name":"x","width":150,"height":100}""");
        Assert.AreEqual((150, 100), (presets.Saved!.Map.Width, presets.Saved.Map.Height));
    }

    [TestMethod]
    public async Task LargestSizeIsPlayedByALiveRun()
    {
        await using var host = new SeriesApi();

        var started = await AssertCreatedAsync(host, "/api/live-runs", """{"width":150,"height":100,"maxTurns":1,"seed":1}""");

        var path = $"/api/live-runs/{started.GetProperty("id").GetString()}";
        LiveRunDto liveRun;
        while ((liveRun = await ReadAsync<LiveRunDto>(host, path)).State == "Running")
        {
            await Task.Delay(20, TestContext.CancellationToken);
        }

        Assert.AreEqual(("Completed", 150, 100, 3), (liveRun.State, liveRun.Width, liveRun.Height, liveRun.Steps));
        var map = await ReadAsync<MapDto>(host, $"{path}/state?step=0");
        Assert.AreEqual((150, 100, 3001), (map.Width, map.Height, map.Objects!.Count));
    }

    /// <summary>The trainer is off: a valid start is 503, never 400.</summary>
    [TestMethod]
    [DataRow("""{"stages":[STAGE]}""")]
    [DataRow("""{"stages":[STAGE,STAGE,STAGE,STAGE,STAGE,STAGE,STAGE,STAGE,STAGE,STAGE]}""", DisplayName = "Ten stages")]
    [DataRow("""{"actorSpeed":10,"stages":[{"width":150,"height":10,"maxTurns":2000}]}""")]
    [DataRow("""{"actorSpeed":2,"stages":[{"width":10,"height":100,"episodes":1000000,"maxTurns":10000}]}""")]
    [DataRow("""{"actorSpeed":3,"stages":[STAGE,STAGE,{"width":10,"height":10,"episodes":100,"maxTurns":6666}]}""")]
    public async Task ValidStagesGetAsFarAsTheTrainer(string body)
    {
        await using var host = new SeriesApi();

        using var response = await host.SendAsync(
            HttpMethod.Post,
            Trainings,
            Json(body.Replace("STAGE", Largest, StringComparison.Ordinal)),
            TestContext.CancellationToken);

        Assert.AreEqual(
            HttpStatusCode.ServiceUnavailable,
            response.StatusCode,
            await response.Content.ReadAsStringAsync(TestContext.CancellationToken));
    }

    [TestMethod]
    [DataRow("""{"stages":[]}""", "stages")]
    [DataRow("""{"stages":[STAGE,STAGE,STAGE,STAGE,STAGE,STAGE,STAGE,STAGE,STAGE,STAGE,STAGE]}""", "stages",
        DisplayName = "Eleven valid stages")]
    [DataRow("""{"stages":[STAGE,STAGE,{"width":10,"height":10,"maxTurns":6667}]}""", "stages[2].maxTurns",
        DisplayName = "20,001 steps in the third stage")]
    [DataRow("""{"actorSpeed":10,"stages":[{"width":150,"height":10,"maxTurns":2001}]}""", "stages[0].maxTurns")]
    [DataRow("""{"stages":[STAGE,null]}""", "stages[1]")]
    // Two errors, of which one is needed for the turns that are omitted.
    [DataRow("""{"actorSpeed":0,"stages":[STAGE]}""", "actorSpeed")]
    [DataRow("""{"actorSpeed":0,"stages":[{}]}""", "actorSpeed", "stages[0].height", "stages[0].width")]
    [DataRow("""{"actorSpeed":0,"stages":[STAGE,null]}""", "actorSpeed", "stages[1]")]
    [DataRow("""{"actorSpeed":-2147483648,"stages":[STAGE]}""", "actorSpeed")]
    [DataRow("""{"actorSpeed":2147483647,"stages":[{"width":10,"height":10,"maxTurns":2147483647}]}""",
        "actorSpeed", "stages[0].maxTurns")]
    [DataRow("""{"stages":[{"height":10}]}""", "stages[0].width")]
    [DataRow("""{"stages":[{"width":10}]}""", "stages[0].height")]
    [DataRow("""{"stages":[{"width":2147483647,"height":-2147483648}]}""", "stages[0].height", "stages[0].width")]
    [DataRow("""{"stages":[{"width":10.5,"height":10}]}""", "stages[0].width")]
    [DataRow("""{"stages":[{"width":10,"height":10,"maxTurns":2147483647}]}""", "stages[0].maxTurns")]
    public async Task InvalidStagesAreRejectedBeforeTheTrainerIsAsked(string body, params string[] fields)
    {
        await using var host = new SeriesApi();

        await host.AssertInvalidAsync(
            HttpMethod.Post,
            Trainings,
            Json(body.Replace("STAGE", Largest, StringComparison.Ordinal)),
            fields,
            TestContext.CancellationToken);
    }

    private async Task<T> ReadAsync<T>(SeriesApi host, string path) =>
        JsonSerializer.Deserialize<T>(await host.GetAsync(path, TestContext.CancellationToken), JsonSerializerOptions.Web)!;

    private async Task<JsonElement> AssertCreatedAsync(SeriesApi host, string path, string body)
    {
        using var response = await host.SendAsync(HttpMethod.Post, path, Json(body), TestContext.CancellationToken);
        var text = await response.Content.ReadAsStringAsync(TestContext.CancellationToken);
        Assert.AreEqual(HttpStatusCode.Created, response.StatusCode, text);
        return JsonElement.Parse(text);
    }

    private sealed class SavedPresets : ISavePreset
    {
        public PresetSettings? Saved { get; private set; }

        public Task<AddedPreset> ExecuteAsync(
            string name,
            PresetSettings settings,
            bool useRadiusOfModel,
            bool useRadiusOfEnemyModel,
            CancellationToken cancellationToken)
        {
            Saved = settings;
            return Task.FromResult(new AddedPreset(5, settings, null));
        }
    }
}
