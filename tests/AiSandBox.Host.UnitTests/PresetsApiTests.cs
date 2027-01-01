using System.Net;
using AiSandBox.SharedKernel;
using AiSandBox.Simulation.Contracts;
using Microsoft.Extensions.DependencyInjection;
using static AiSandBox.Host.UnitTests.SeriesApi;

namespace AiSandBox.Host.UnitTests;

/// <summary>The requests of presets, without a database.</summary>
[TestClass]
public sealed class PresetsApiTests
{
    public required TestContext TestContext { get; init; }

    [TestMethod]
    public async Task ListHasEveryPreset()
    {
        var presets = new FakePresets();
        await using var host = new SeriesApi(presets.Register);

        Assert.AreEqual(
            """
            [{"id":1,"name":"Default","width":10,"height":10,"blockSharePercent":20,"maxTurns":200,"actorSpeed":3,"visionRadius":5,"brain":"Random","modelId":null,"modelName":null,"enemies":{"way":"FixedNumber","value":null,"count":0,"distance":5,"speed":2,"visionRadius":5,"brain":"Chaser","modelId":null,"modelName":null,"modelDeleted":false}}]
            """,
            await host.GetAsync("/api/presets", TestContext.CancellationToken));
    }

    [TestMethod]
    [DataRow(
        """{"name":"Large map","width":100,"height":1,"blockSharePercent":0,"maxTurns":10000,"actorSpeed":10,"visionRadius":0,"brain":"random"}""",
        """{"id":5,"name":"Large map","width":100,"height":1,"blockSharePercent":0,"maxTurns":10000,"actorSpeed":10,"visionRadius":0,"brain":"Random","modelId":null,"modelName":null,"enemies":{"way":"FixedNumber","value":null,"count":0,"distance":5,"speed":2,"visionRadius":5,"brain":"Chaser","modelId":null,"modelName":null,"modelDeleted":false}}""")]
    [DataRow(
        """{"name":"x"}""",
        """{"id":5,"name":"x","width":10,"height":10,"blockSharePercent":20,"maxTurns":200,"actorSpeed":3,"visionRadius":5,"brain":"Random","modelId":null,"modelName":null,"enemies":{"way":"FixedNumber","value":null,"count":0,"distance":5,"speed":2,"visionRadius":5,"brain":"Chaser","modelId":null,"modelName":null,"modelDeleted":false}}""")]
    [DataRow(
        """{"name":"x","brain":"trainedModel","modelId":3}""",
        """{"id":5,"name":"x","width":10,"height":10,"blockSharePercent":20,"maxTurns":200,"actorSpeed":3,"visionRadius":7,"brain":"TrainedModel","modelId":3,"modelName":"Mine","enemies":{"way":"FixedNumber","value":null,"count":0,"distance":5,"speed":2,"visionRadius":5,"brain":"Chaser","modelId":null,"modelName":null,"modelDeleted":false}}""",
        DisplayName = "The radius is the one of the model")]
    public async Task SaveReturnsThePreset(string body, string answer)
    {
        var presets = new FakePresets();
        await using var host = new SeriesApi(presets.Register);

        using var response = await host.SendAsync(
            HttpMethod.Post, "/api/presets", Json(body), TestContext.CancellationToken);

        Assert.AreEqual(HttpStatusCode.Created, response.StatusCode);
        Assert.AreEqual(answer, await response.Content.ReadAsStringAsync(TestContext.CancellationToken));
        Assert.IsNotNull(presets.Saved);
    }

    [TestMethod]
    [DataRow("", "name")]
    [DataRow("{}", "name")]
    [DataRow("""{"name":""}""", "name")]
    [DataRow("""{"name":" x"}""", "name")]
    [DataRow("""{"name":"x\t"}""", "name")]
    [DataRow("""{"name":"123456789012345678901234567890123456789012345678901"}""", "name")]
    [DataRow("""{"name":"x","visionRadius":101}""", "visionRadius")]
    [DataRow("""{"name":"x","brain":"TrainedModel"}""", "modelId")]
    [DataRow("""{"name":"x","modelId":1}""", "modelId")]
    [DataRow("""{"name":"x","width":1,"height":101,"blockSharePercent":51,"maxTurns":0,"actorSpeed":11,"visionRadius":-2,"brain":"Clever"}""",
        "actorSpeed", "blockSharePercent", "brain", "height", "maxTurns", "visionRadius", "width")]
    public async Task SaveRejectsAPresetThatIsNotValid(string body, params string[] fields)
    {
        var presets = new FakePresets();
        await using var host = new SeriesApi(presets.Register);

        await host.AssertInvalidAsync(HttpMethod.Post, "/api/presets", Json(body), fields, TestContext.CancellationToken);

        Assert.IsNull(presets.Saved);
    }

    [TestMethod]
    public async Task RefusalsHaveTheirCodes()
    {
        var presets = new FakePresets();
        await using var host = new SeriesApi(presets.Register);

        foreach (var (failure, code) in new (Exception, string)[]
        {
            (new PresetNameTakenException(), "PresetNameTaken"),
            (new PresetLimitException(), "PresetLimitReached"),
        })
        {
            presets.Failure = failure;
            await host.AssertFailedAsync(
                HttpMethod.Post, "/api/presets", Json("""{"name":"x"}"""), HttpStatusCode.Conflict, code, TestContext.CancellationToken);
        }

        presets.Failure = new LastPresetException();
        await host.AssertFailedAsync(
            HttpMethod.Delete, "/api/presets/1", null, HttpStatusCode.Conflict, "LastPreset", TestContext.CancellationToken);
        presets.Failure = new PresetNotFoundException(9);
        await host.AssertFailedAsync(
            HttpMethod.Delete, "/api/presets/9", null, HttpStatusCode.NotFound, "PresetNotFound", TestContext.CancellationToken);
    }

    [TestMethod]
    public async Task DeleteTakesAnId()
    {
        var presets = new FakePresets();
        await using var host = new SeriesApi(presets.Register);

        using var response = await host.SendAsync(
            HttpMethod.Delete, "/api/presets/9", null, TestContext.CancellationToken);

        Assert.AreEqual(HttpStatusCode.NoContent, response.StatusCode);
        Assert.AreEqual(9, presets.Deleted);
        await host.AssertInvalidAsync(HttpMethod.Delete, "/api/presets/abc", null, ["id"], TestContext.CancellationToken);
    }

    [TestMethod]
    [DataRow("GET", "/api/presets", null)]
    [DataRow("POST", "/api/presets", """{"name":"x"}""")]
    [DataRow("DELETE", "/api/presets/1", null)]
    public async Task WithoutADatabaseTheAnswerIsNotReady(string method, string path, string? body)
    {
        await using var host = new SeriesApi();

        await host.AssertFailedAsync(
            new HttpMethod(method),
            path,
            body is null ? null : Json(body),
            HttpStatusCode.ServiceUnavailable,
            "DatabaseNotReady",
            TestContext.CancellationToken);
    }

    private sealed class FakePresets : IListPresets, ISavePreset, IDeletePreset
    {
        public string? Saved { get; private set; }

        public long? Deleted { get; private set; }

        /// <summary>Thrown by the commands when it is set.</summary>
        public Exception? Failure { get; set; }

        public void Register(IServiceCollection services) => services
            .AddSingleton<IListPresets>(this)
            .AddSingleton<ISavePreset>(this)
            .AddSingleton<IDeletePreset>(this);

        public Task<IReadOnlyList<Preset>> ExecuteAsync(CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<Preset>>([new Preset(1, "Default", new PresetSettings { EnemyAmount = EnemyAmount.Fixed(0) })]);

        /// <summary>The model has the radius 7.</summary>
        public Task<AddedPreset> ExecuteAsync(
            string name,
            PresetSettings settings,
            bool useRadiusOfModel,
            bool useRadiusOfEnemyModel,
            CancellationToken cancellationToken)
        {
            if (Failure is not null)
            {
                return Task.FromException<AddedPreset>(Failure);
            }

            Saved = name;
            return Task.FromResult(new AddedPreset(
                5,
                useRadiusOfModel ? settings with { VisionRadius = 7 } : settings,
                settings.ModelId is null ? null : "Mine"));
        }

        public Task ExecuteAsync(long id, CancellationToken cancellationToken)
        {
            Deleted = id;
            return Failure is null ? Task.CompletedTask : Task.FromException(Failure);
        }
    }
}
