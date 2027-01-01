using AiSandBox.Api.Dtos;
using AiSandBox.UI.Web.Api;

namespace AiSandBox.UI.Web.UnitTests.Features.Statistics.Charts;

internal static class ChartData
{
    /// <summary>
    /// A point of 10 episodes, of which the given number found the exit; the others were caught. Place: 1 s and 10 episodes for
    /// every number.
    /// </summary>
    public static TrainingPointDto Point(int number, long exits, int stage = 1, params TrainingPointSideDto[] sides) => new()
    {
        Number = number,
        Stage = stage,
        RunningMilliseconds = 1_000 * number,
        TotalEpisodes = 10 * number,
        TotalSteps = 100 * number,
        Episodes = 10,
        Exits = exits,
        Catches = 10 - exits,
        TurnLimits = 0,
        Steps = 100,
        Collisions = new CollisionSumsDto(20, 0, 0, 0),
        Sides = sides is [] ? [Side(ActorSides.Hero)] : sides,
    };

    public static TrainingPointSideDto Side(
        string side, double rewards = 0, long episodes = 10, double? randomness = null, double? prediction = null) =>
        new(side, rewards, episodes, randomness, prediction);

    public static TrainingSideDto LearningSide(string side) => new(side, 1, HasUsableModel: true, SeesEnemies: true);

    public static TrainingSummaryDto Summary(long id, string state, int points, params string[] sides) => new()
    {
        Id = id,
        Name = $"Training number {id}",
        Experiment = null,
        State = state,
        Sides = sides is [] ? [ActorSides.Hero] : sides,
        CurrentStage = null,
        Created = TestData.Now,
        RunningSeconds = 0,
        Points = points,
        Queue = null,
    };

    public static SeriesDto Series(long id, int width = 20, int height = 20) =>
        TestData.CreateSeries(id, SeriesStates.Completed) with
        {
            Width = width, Height = height, Episodes = 10, Won = 5, Lost = 5, Failed = 0, Seed = 1,
        };

    /// <summary>10 episodes with 3 exits, 4 catches, 2 turn limits and 1 failed.</summary>
    public static SeriesFiguresDto Figures(SeriesDto series) => TestData.CreateFigures(series with { Won = 3, Lost = 6, Failed = 1 })
        with
        {
            Losses = [new LossCountDto("TurnLimitReached", 2), new LossCountDto("Caught", 4)],
        };
}
