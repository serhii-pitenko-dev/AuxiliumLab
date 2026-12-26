namespace AiSandBox.Simulation.Contracts;

/// <param name="Seed">For the random numbers of the trainer.</param>
/// <param name="InputVersion">One of <see cref="ModelInputVersion"/>, the same for all sides.</param>
/// <param name="Sides">Those that learn, each once, the hero first.</param>
/// <param name="LearningsPerPhase">
/// 0: all sides learn at the same time. Otherwise two sides take turns in the order of the list and change after this number of
/// learnings.
/// </param>
public sealed record TrainerStart(
    long Seed, int InputVersion, IReadOnlyList<LearningSide> Sides, int LearningsPerPhase = 0);
