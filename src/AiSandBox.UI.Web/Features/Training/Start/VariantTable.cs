using AiSandBox.Api.Dtos;
using AiSandBox.SharedKernel;
using AiSandBox.UI.Web.Api;

namespace AiSandBox.UI.Web.Features.Training.Start;

/// <summary>
/// The switch <em>Several variants</em>, their number, and the settings that vary with a value for each. It only keeps them: what
/// they mean together with the common settings is a question for <see cref="TrainingForm"/>, which also makes every change.
/// While the switch is off, it is kept and counts for nothing.
/// </summary>
internal sealed class VariantTable(LimitsDto counts)
{
    private readonly List<VaryingRow> rows = [];

    /// <summary>What the values of the row of the enemies mean. In another way they would be other numbers of enemies.</summary>
    private EnemyWay wayOfEnemies;

    public bool IsOn { get; private set; }

    /// <summary>Of the variants. It is always possible, see <see cref="TypedCount"/>.</summary>
    public int Count { get; private set; } = counts.Min;

    /// <summary>As it stands in its field.</summary>
    public int? TypedCount { get; private set; } = counts.Min;

    /// <summary>In the order in which they were added.</summary>
    public IReadOnlyList<VaryingRow> Rows => rows;

    /// <summary>The settings whose rows the last changes of the form have taken away. Empty again when the user changes the rows.</summary>
    public IReadOnlyList<string> Removed { get; private set; } = [];

    public void Switch(bool isOn) => (IsOn, Removed) = (isOn, []);

    public VaryingRow? Find(string setting) => rows.Find(row => row.Setting == setting);

    /// <summary>It varies in the training that would be started now.</summary>
    public bool Varies(string setting) => IsOn && Find(setting) is not null;

    /// <param name="count">As it was typed. One that is not possible changes no variant.</param>
    /// <param name="getCommon">The cell of a new variant.</param>
    public void SetCount(int? count, Func<VaryingField, VaryingCell> getCommon)
    {
        TypedCount = count;
        if (count is not { } number || !TrainingStageFields.IsWithin(counts, number))
        {
            return;
        }

        foreach (var row in rows)
        {
            if (row.Cells.Count > number)
            {
                row.Cells.RemoveRange(number, row.Cells.Count - number);
            }

            while (row.Cells.Count < number)
            {
                row.Cells.Add(getCommon(row.Field));
            }
        }

        Count = number;
    }

    public void Add(string setting, EnemyWay way, Func<VaryingField, VaryingCell> getCommon)
    {
        Removed = [];
        rows.Add(new VaryingRow(setting, Enumerable.Repeat(getCommon(VaryingField.Of(setting)), Count)));
        if (setting == VaryingSettings.EnemyValue)
        {
            wayOfEnemies = way;
        }
    }

    /// <summary>Switches it on with the variants of an experiment.</summary>
    /// <param name="count">Of the variants, within the limits.</param>
    /// <param name="filled">The rows, each with a cell for every variant.</param>
    /// <param name="way">What the values of the enemies mean.</param>
    public void Fill(int count, IEnumerable<VaryingRow> filled, EnemyWay way)
    {
        (IsOn, Count, TypedCount, Removed, wayOfEnemies) = (true, count, count, [], way);
        rows.Clear();
        rows.AddRange(filled);
    }

    public void Remove(VaryingRow row)
    {
        Removed = [];
        rows.Remove(row);
    }

    /// <summary>Takes away the rows that no longer fit the common settings.</summary>
    /// <param name="possible">The settings that can vary now.</param>
    /// <param name="way">What a value of the enemies means now.</param>
    public void RemoveWhatDoesNotFit(IReadOnlyCollection<string> possible, EnemyWay way)
    {
        var gone = rows
            .Where(row => !possible.Contains(row.Setting) || (row.Setting == VaryingSettings.EnemyValue && way != wayOfEnemies))
            .ToList();
        if (gone.Count > 0)
        {
            gone.ForEach(row => rows.Remove(row));
            Removed = [.. Removed, .. gone.Select(row => row.Setting)];
        }
    }

    /// <summary>The values of a variant.</summary>
    /// <param name="common">What does not vary has them.</param>
    /// <param name="variant">From 0.</param>
    public TrainingValues GetValues(TrainingValues common, int variant) =>
        rows.Aggregate(common, (values, row) => row.Apply(values, variant));
}
