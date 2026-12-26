using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.Application.LiveRuns;

/// <summary>The trained model of one side of a live run.</summary>
/// <param name="Name">At the start.</param>
/// <param name="Load">Called once, by the live run, which disposes the model after its episode.</param>
internal sealed record LiveRunModel(string Name, Func<ITrainedModel> Load);
