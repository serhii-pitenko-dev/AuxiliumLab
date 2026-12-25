using AiSandBox.Simulation.Application.Queries;
using AiSandBox.Simulation.Contracts;
using Microsoft.EntityFrameworkCore;

namespace AiSandBox.Simulation.Infrastructure;

internal static class QueueReading
{
    /// <summary>Called in a snapshot, so that both tables are seen at one moment.</summary>
    public static async Task<QueueOrder> ReadQueueAsync(this SimulationDbContext context, CancellationToken cancellationToken)
    {
        var series = await context.Series
            .Where(item => item.State == SeriesState.Queued
                || item.State == SeriesState.Running
                || item.State == SeriesState.Interrupted)
            .Select(item => new QueueEntry(
                QueueItemKind.Series,
                item.Id,
                null,
                item.QueuePosition,
                item.State == SeriesState.Running ? QueueHolderState.Running
                    : item.State == SeriesState.Interrupted ? QueueHolderState.Interrupted
                    : null))
            .ToListAsync(cancellationToken);
        var trainings = await context.Trainings
            .Where(item => item.State == TrainingState.Queued || item.State == TrainingState.Running)
            .Select(item => new QueueEntry(
                QueueItemKind.Training,
                item.Id,
                item.Name,
                item.QueuePosition,
                item.State == TrainingState.Running ? QueueHolderState.Running : null))
            .ToListAsync(cancellationToken);
        return new QueueOrder([.. series, .. trainings]);
    }
}
