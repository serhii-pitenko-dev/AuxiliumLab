using AiSandBox.Api.Dtos;
using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Host.Trainings;

/// <summary>The one queue of series and trainings.</summary>
internal static class QueueMapping
{
    public static QueuePlaceDto ToDto(this QueuePlace place) => new(
        place.Before,
        place.HeldBy is { } holder
            ? new QueueHolderDto(holder.Kind.ToString(), holder.Id, holder.Name, holder.State.ToString())
            : null);
}
