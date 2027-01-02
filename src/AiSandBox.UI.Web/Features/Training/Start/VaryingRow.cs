using AiSandBox.Api.Dtos;
using AiSandBox.UI.Web.Features.EpisodeForms;

namespace AiSandBox.UI.Web.Features.Training.Start;

/// <summary>The value of one setting in one variant, as it stands in its field.</summary>
/// <param name="Number">
/// Not of a brain. In a row of a vision radius it is that for a brain without a model: it is kept while the variant plays with one.
/// </param>
/// <param name="Brain">Only of a brain.</param>
/// <param name="RadiusOfModel">Of the model in <paramref name="Brain"/>.</param>
internal sealed record VaryingCell(decimal? Number = null, BrainChoice? Brain = null, int? RadiusOfModel = null);

/// <summary>
/// A setting that varies, with one cell per variant. A row is this object: one that is removed and added again is another one.
/// </summary>
public sealed class VaryingRow
{
    internal VaryingRow(string setting, IEnumerable<VaryingCell> cells) => (Field, Cells) = (VaryingField.Of(setting), [.. cells]);

    internal VaryingField Field { get; }

    internal string Setting => Field.Setting;

    /// <summary>In the order of the variants.</summary>
    internal List<VaryingCell> Cells { get; }

    /// <summary>The values of a variant with that of this row.</summary>
    /// <param name="values">Those that it has without the row.</param>
    /// <param name="variant">From 0.</param>
    internal TrainingValues Apply(TrainingValues values, int variant)
    {
        var cell = Cells[variant];
        return !Field.IsBrain ? Field.Set(values, cell.Number)
            : Field.Side == ActorSides.Hero
                ? values with { Brain = cell.Brain!, ModelVisionRadius = cell.RadiusOfModel }
                : values with { EnemyBrain = cell.Brain!, ModelEnemyVisionRadius = cell.RadiusOfModel };
    }
}
