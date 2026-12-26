using AiSandBox.Api.Dtos;
using AiSandBox.UI.Web.Api;

namespace AiSandBox.UI.Web.Features.Statistics.Charts.Trainings;

/// <summary>What is ticked in <see cref="AddTrainingsDialog"/>, over all pages of its list.</summary>
/// <param name="shown">What is on the charts already.</param>
internal sealed class TrainingChoice(TrainingSet shown)
{
    private readonly Dictionary<long, (TrainingSummaryDto Training, HashSet<string> Sides)> ticked = [];

    /// <summary>How many trainings can still be ticked. The second side of one that counts already is free.</summary>
    public int Left => shown.Left - ticked.Keys.Count(id => shown.Find(id) is null);

    public bool IsEmpty => ticked.Count == 0;

    /// <summary>The trainings with their ticked sides, in the order in which they were ticked.</summary>
    public IReadOnlyList<(TrainingSummaryDto Training, IReadOnlyCollection<string> Sides)> Ticked =>
        [.. ticked.Values.Select(item => (item.Training, (IReadOnlyCollection<string>)item.Sides))];

    /// <summary>Why a training cannot be added, null when it can.</summary>
    /// <param name="points">How many are saved.</param>
    /// <param name="state">One of <see cref="TrainingStates"/>.</param>
    public static string? GetReason(int points, string state) => points > 0
        ? null
        : state is TrainingStates.Completed or TrainingStates.Failed ? "no data recorded" : "no data yet";

    /// <summary>The line is on the charts already.</summary>
    public bool IsShown(long id, string side) => shown.Find(id)?.IsShown(side) == true;

    public bool IsTicked(long id, string side) => ticked.TryGetValue(id, out var item) && item.Sides.Contains(side);

    public bool CanTick(TrainingSummaryDto training, string side) =>
        !IsShown(training.Id, side)
        && GetReason(training.Points, training.State) is null
        && (Left > 0 || ticked.ContainsKey(training.Id) || shown.Find(training.Id) is not null);

    public void Tick(TrainingSummaryDto training, string side, bool isTicked)
    {
        if (!isTicked)
        {
            if (ticked.TryGetValue(training.Id, out var known) && known.Sides.Remove(side) && known.Sides.Count == 0)
            {
                ticked.Remove(training.Id);
            }
        }
        else if (CanTick(training, side))
        {
            if (!ticked.TryGetValue(training.Id, out var known))
            {
                known = ticked[training.Id] = (training, []);
            }

            known.Sides.Add(side);
        }
    }
}
