using AiSandBox.Api.Dtos;
using AiSandBox.UI.Web.Api;

namespace AiSandBox.UI.Web.UnitTests.Features.Training;

/// <summary>Experiments as Host would return them: the counts follow from the trainings.</summary>
internal static class ExperimentData
{
    /// <param name="varying">The settings that vary. Those that change the game are known from it.</param>
    /// <param name="variants">The trainings that are left, with their numbers.</param>
    /// <param name="count">Of the variants at the start. Null: none was deleted.</param>
    public static ExperimentDto Create(string[] varying, (int Variant, TrainingDto Training)[] variants, int? count = null)
    {
        var states = variants.Select(item => item.Training.State).ToList();
        var ended = states.Count(state => state is TrainingStates.Completed or TrainingStates.Failed);
        return new ExperimentDto
        {
            Id = 7,
            Name = "Exits",
            VaryingSettings = varying,
            GameSettings = [.. varying.Where(IsOfGame)],
            Created = TestData.Now,
            Status = new ExperimentStatusDto(
                ended == states.Count ? "Ended" : states.TrueForAll(state => state == TrainingStates.Queued) ? "Queued" : "Running",
                count ?? variants.Length,
                variants.Length,
                ended,
                states.Count(state => state == TrainingStates.Failed),
                (count ?? variants.Length) - variants.Length),
            TimeLeft = null,
            Variants = [.. variants.Select(item => new ExperimentVariantDto(item.Variant, item.Training))],
        };
    }

    /// <summary>
    /// A training of three stages. Its success so far is that of every finished one; the next stage is running with another success.
    /// </summary>
    /// <param name="finished">How many stages have ended.</param>
    public static TrainingDto Training(
        long id, string state, int finished = 0, double? found = null, double? caught = null, double? steps = null) =>
        TestData.CreateTraining(id, state, [.. Enumerable.Range(1, 3).Select(number =>
            number <= finished
                ? TestData.CreateStage(number, TrainingStageStates.Reached, 10_000, found) with
                {
                    CaughtRate = caught, AverageWonSteps = steps,
                }
                : number == finished + 1 && state is TrainingStates.Running or TrainingStates.Failed
                    ? TestData.CreateStage(number, TrainingStageStates.Running, 50, 0.999) with { CaughtRate = 0.999 }
                    : TestData.CreateStage(number))]) with
        {
            Name = $"Exits v{id % 10}",
        };

    private static bool IsOfGame(string setting) => setting is VaryingSettings.BlockSharePercent or VaryingSettings.ActorSpeed
        or VaryingSettings.VisionRadius or VaryingSettings.ActorBrain or VaryingSettings.EnemyValue or VaryingSettings.EnemyDistance
        or VaryingSettings.EnemySpeed or VaryingSettings.EnemyVisionRadius or VaryingSettings.EnemyBrain;
}
