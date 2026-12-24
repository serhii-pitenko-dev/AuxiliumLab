using AiSandBox.Simulation.Domain;

namespace AiSandBox.Simulation.Application;

/// <summary>Series and trainings of one moment, each in the order of the queue.</summary>
internal sealed record QueueContent(IReadOnlyList<Series> Series, IReadOnlyList<Training> Trainings);
