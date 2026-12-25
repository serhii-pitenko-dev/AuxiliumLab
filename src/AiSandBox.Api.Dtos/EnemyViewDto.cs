namespace AiSandBox.Api.Dtos;

/// <summary>What all enemies together see on a map or after a step.</summary>
/// <param name="Cells">
/// The cells that at least one enemy with a limited vision radius sees, in runs like <see cref="ViewedStepDto.Visible"/>. Empty
/// when every enemy sees the whole map.
/// </param>
/// <param name="SeesWholeMap">The enemies have the vision radius -1. No area is drawn for it.</param>
/// <param name="SeesHero">At least one enemy sees the hero.</param>
public sealed record EnemyViewDto(IReadOnlyList<CellRunDto> Cells, bool SeesWholeMap, bool SeesHero);
