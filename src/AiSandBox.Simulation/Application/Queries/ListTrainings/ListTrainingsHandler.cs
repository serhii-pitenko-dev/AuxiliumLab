using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.Application.Queries.ListTrainings;

internal sealed class ListTrainingsHandler(IListTrainingsReader reader, SeriesDatabase database) : IListTrainings
{
    public async Task<TrainingList> ExecuteAsync(int skip, int take, CancellationToken cancellationToken)
    {
        var page = await database.ReadAsync(token => reader.ListAsync(skip, take, token), cancellationToken);
        return new TrainingList([.. page.Items.Select(training => training.ToSummary())], page.Total);
    }
}
