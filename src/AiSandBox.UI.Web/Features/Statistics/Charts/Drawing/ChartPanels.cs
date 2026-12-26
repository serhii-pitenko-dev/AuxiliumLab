namespace AiSandBox.UI.Web.Features.Statistics.Charts.Drawing;

/// <summary>What can be chosen for an axis.</summary>
public interface IAxisChoice
{
    string Name { get; }
}

/// <summary>One chart of the page.</summary>
public sealed class ChartPanel<TVertical>(TVertical vertical)
{
    public TVertical Vertical { get; set; } = vertical;
}

/// <summary>The charts of one kind and their axes. It is kept while the page is open.</summary>
/// <param name="horizontal">The default of the horizontal axis, which all charts have in common.</param>
/// <param name="vertical">The default of the vertical axis of a new chart.</param>
public sealed class ChartPanels<THorizontal, TVertical>(THorizontal horizontal, TVertical vertical)
{
    public const int Max = 6;

    private readonly List<ChartPanel<TVertical>> all = [new(vertical)];

    public THorizontal Horizontal { get; set; } = horizontal;

    /// <summary>At least one.</summary>
    public IReadOnlyList<ChartPanel<TVertical>> All => all;

    public bool CanAdd => all.Count < Max;

    public void Add()
    {
        if (CanAdd)
        {
            all.Add(new ChartPanel<TVertical>(vertical));
        }
    }

    public bool CanRemove(ChartPanel<TVertical> panel) => panel != all[0];

    public void Remove(ChartPanel<TVertical> panel)
    {
        if (CanRemove(panel))
        {
            all.Remove(panel);
        }
    }
}
