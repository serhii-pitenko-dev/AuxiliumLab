using System.Net;
using System.Text.Json;
using AiSandBox.Api.Dtos;
using AiSandBox.SharedKernel;

namespace AiSandBox.IntegrationTests;

/// <summary>Spec 0012, AC-8 and AC-10 with the real database: the GoRight brain is saved, read and really plays.</summary>
[TestClass]
[DoNotParallelize]
public sealed class GoRightTests
{
    private const string Brain = "GoRight";

    private static PostgresServer server = null!;

    public required TestContext TestContext { get; init; }

    [ClassInitialize]
    public static async Task StartServer(TestContext context) =>
        server = await PostgresServer.StartAsync(context.CancellationToken);

    [ClassCleanup]
    public static async Task RemoveServer()
    {
        if (server is not null)
        {
            await server.DisposeAsync();
        }
    }

    [TestMethod]
    public async Task PresetKeepsTheBrain()
    {
        await using var scenario = await SeriesScenario.StartAsync(server, TestContext.CancellationToken);

        var (status, text, _) = await scenario.PostAsync("/presets", new SavePresetDto { Name = "right", Brain = "goright" });

        Assert.AreEqual(HttpStatusCode.Created, status, text);
        Assert.AreEqual(Brain, JsonElement.Parse(text).GetProperty("brain").GetString());
        await scenario.RestartAsync();
        var presets = (await scenario.ReadAsync<PresetDto[]>("/presets")).ToDictionary(preset => preset.Name, preset => preset.Brain);
        Assert.AreEqual((Brain, "Random"), (presets["right"], presets["Default"]));
    }

    [TestMethod]
    public async Task RecordingsOfASeriesHaveTheStepsOfTheCase()
    {
        const int episodes = 12;
        await using var scenario = await SeriesScenario.StartAsync(server, TestContext.CancellationToken);
        var map = BrainCases.All.Single(item => item.Name.StartsWith("B-06 ", StringComparison.Ordinal));

        var series = await scenario.RunSeriesAsync(new StartSeriesDto
        {
            Episodes = episodes,
            Seed = 6,
            Brain = Brain,
            VisionRadius = map.Radius,
            Recording = new RecordingSettingsDto(),
            Map = new MapDto
            {
                Width = map.State.Width,
                Height = map.State.Height,
                Objects =
                [
                    .. map.State.Objects.Select(item => new MapObjectDto
                    {
                        Id = item.Id,
                        Kind = item.Kind.ToString().ToLowerInvariant(),
                        X = item.Position.X,
                        Y = item.Position.Y,
                    }),
                ],
            },
        });

        Assert.AreEqual((Brain, episodes, episodes), (series.Brain, series.Won, series.Recordings));
        var sides = new HashSet<bool>();
        for (var number = 1; number <= episodes; number++)
        {
            var recording = await ReadRecordingAsync(scenario, series.Id, number);

            // The first number of the actor's own sequence gives the side.
            var seed = new EpisodeKey(6, number).Seed;
            Assert.AreEqual(seed, recording.Summary.Seed);
            var goesUp = new Pcg32(unchecked((ulong)seed), 1).Next(2) == 0;
            sides.Add(goesUp);
            Assert.AreSequenceEqual(
                (goesUp ? map.Up : map.Down).Actions.Select(EveryMove.GetName),
                recording.Body.Steps.Select(step => step.Action),
                $"Episode {number}, up: {goesUp}");
        }

        Assert.HasCount(2, sides);
    }

    [TestMethod]
    public async Task EpisodesAfterAResumeHaveTheSameStepsAsWithoutTheStop()
    {
        const int episodes = 8;
        const int playedBefore = 3;
        await using var scenario = await SeriesScenario.StartAsync(server, TestContext.CancellationToken);
        var settings = new StartSeriesDto
        {
            Episodes = episodes, Seed = 12, Threads = 1, Brain = Brain, VisionRadius = 2, Width = 20, Height = 20,
            BlockSharePercent = 30, Recording = new RecordingSettingsDto(),
        };
        var whole = await scenario.RunSeriesAsync(settings);

        scenario.Brain.Holds = key => key.Number > playedBefore;
        var id = (await scenario.StartSeriesAsync(settings)).Id;
        await scenario.Host.WaitForSeriesAsync(id, series => series.Done == playedBefore, TestContext.CancellationToken);
        Assert.AreEqual(HttpStatusCode.NoContent, await scenario.SendAsync(HttpMethod.Post, $"/{id}/stop"));
        Assert.AreEqual(("Stopped", playedBefore), ((await scenario.GetAsync(id)).State, (await scenario.GetAsync(id)).Done));
        scenario.Brain.Release();
        Assert.AreEqual(HttpStatusCode.NoContent, await scenario.SendAsync(HttpMethod.Post, $"/{id}/resume"));
        var resumed = await scenario.WaitForStateAsync(id, "Completed");

        Assert.AreEqual((Brain, episodes), (resumed.Brain, resumed.Recordings));
        for (var number = 1; number <= episodes; number++)
        {
            var expected = await ReadBodyAsync(whole.Id, number);
            Assert.AreEqual(expected, await ReadBodyAsync(id, number), $"Episode {number}");
        }

        async Task<string> ReadBodyAsync(long series, int number) =>
            (await scenario.ReadAsync<JsonElement>($"/series/{series}/recordings/{number}")).GetProperty("body").GetRawText();
    }

    [TestMethod]
    [DataRow(null)]
    [DataRow(1)]
    public async Task SeriesOfBothBrainsHaveTheSameConditions(int? otherRadius)
    {
        await using var scenario = await SeriesScenario.StartAsync(server, TestContext.CancellationToken);
        var settings = new StartSeriesDto { Episodes = 5, Seed = 11 };
        var random = await scenario.RunSeriesAsync(settings);
        var goRight = await scenario.RunSeriesAsync(settings with { Brain = Brain, VisionRadius = otherRadius });

        var comparison = await scenario.ReadAsync<SeriesComparisonDto>($"/statistics?seriesId={random.Id}&seriesId={goRight.Id}");

        // Only the brain may differ.
        Assert.AreEqual(otherRadius is null, comparison.SameConditions);
        Assert.AreSequenceEqual(["Random", Brain], comparison.Series.Select(figures => figures.Series.Brain));
    }

    private static Task<RecordingDto> ReadRecordingAsync(SeriesScenario scenario, long series, int number) =>
        scenario.ReadAsync<RecordingDto>($"/series/{series}/recordings/{number}");
}
