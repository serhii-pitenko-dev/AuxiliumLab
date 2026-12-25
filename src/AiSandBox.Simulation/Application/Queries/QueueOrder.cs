using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.Application.Queries;

/// <summary>Calculates the places in the queue, in the same order in which the worker chooses.</summary>
internal sealed class QueueOrder
{
    private readonly Dictionary<(QueueItemKind Kind, long Id), int> placesOfWaiting;
    private readonly int holders;
    private readonly QueueHolder? heldBy;

    /// <param name="entries">All of both kinds that run, are interrupted or wait, from one moment.</param>
    public QueueOrder(IReadOnlyCollection<QueueEntry> entries)
    {
        var ordered = entries.OrderBy(entry => entry.Position).ThenBy(entry => entry.Kind).ThenBy(entry => entry.Id).ToList();
        placesOfWaiting = ordered.Where(entry => entry.Holds is null)
            .Select((entry, place) => (entry, place))
            .ToDictionary(item => (item.entry.Kind, item.entry.Id), item => item.place);
        var holding = ordered.Where(entry => entry.Holds is not null).ToList();
        holders = holding.Count;

        // Never both at the same time, unless a save that was given up is committed late.
        heldBy = holding.OrderBy(entry => entry.Holds).FirstOrDefault() is { } holder
            ? new QueueHolder(holder.Kind, holder.Id, holder.Name, holder.Holds!.Value)
            : null;
    }

    /// <summary>Null when it does not wait.</summary>
    public QueuePlace? Find(QueueItemKind kind, long id) =>
        placesOfWaiting.TryGetValue((kind, id), out var place) ? new QueuePlace(holders + place, heldBy) : null;
}
