using AiSandBox.UI.Web.Features.Statistics.Charts.Drawing;

namespace AiSandBox.UI.Web.Features.Statistics.Charts.Trainings;

/// <summary>The trainings that were added to the charts, in the order in which they were.</summary>
public sealed class TrainingSet
{
    public const int Max = 10;

    private readonly List<ShownTraining> items = [];

    public IReadOnlyList<ShownTraining> Items => items;

    /// <summary>How many can still be added.</summary>
    public int Left => Max - items.Count;

    /// <summary>All have ended and are read.</summary>
    public bool IsComplete => items.TrueForAll(training => training.IsComplete);

    public ShownTraining? Find(long id) => items.Find(training => training.Id == id);

    /// <summary>Adds a training with all its sides, which are not known yet.</summary>
    public void Add(long id)
    {
        if (Find(id) is null && Left > 0)
        {
            items.Add(new ShownTraining(id, GetFreeColor()));
        }
    }

    /// <summary>Adds lines. Those that are there already stay as they are.</summary>
    /// <param name="id">Of the training.</param>
    /// <param name="name">Of the training.</param>
    /// <param name="sides">All that learn, the hero first.</param>
    /// <param name="chosen">Those that get a line, at least one.</param>
    /// <param name="variant">The number in its experiment. Null: it is in none.</param>
    public void Add(
        long id, string name, IReadOnlyList<string> sides, IReadOnlyCollection<string> chosen, int? variant = null)
    {
        if (Find(id) is { } known)
        {
            foreach (var side in chosen)
            {
                known.Show(side);
            }

            return;
        }

        if (Left == 0)
        {
            return;
        }

        var training = new ShownTraining(id, GetFreeColor(), name, sides, variant);
        foreach (var side in sides.Except(chosen))
        {
            training.Hide(side);
        }

        items.Add(training);
    }

    public void Remove(ShownTraining training) => items.Remove(training);

    /// <summary>Removes one line, and the training with its last one.</summary>
    public void Remove(ShownTraining training, string side)
    {
        training.Hide(side);
        if (training.ShownSides is [])
        {
            Remove(training);
        }
    }

    private int GetFreeColor() => ChartColors.GetFree(items.Select(training => training.Color));
}
