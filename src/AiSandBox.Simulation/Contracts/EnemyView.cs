namespace AiSandBox.Simulation.Contracts;

/// <summary>What all enemies together see in a state, for viewing.</summary>
/// <param name="Cells">
/// The cells that at least one enemy with a limited vision radius sees, in runs like <see cref="ViewedStep.Visible"/>. Empty
/// when every enemy sees the whole map.
/// </param>
/// <param name="SeesWholeMap">An enemy has the radius <see cref="EpisodeLimits.WholeMapVision"/>.</param>
/// <param name="SeesHero">At least one enemy sees the hero.</param>
public sealed record EnemyView(IReadOnlyList<CellRun> Cells, bool SeesWholeMap, bool SeesHero);
