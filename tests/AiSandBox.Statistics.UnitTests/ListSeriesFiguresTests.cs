using AiSandBox.Simulation.Contracts;
using AiSandBox.Statistics.Application.Queries.CompareSeries;
using AiSandBox.Statistics.Application.Queries.ListSeriesFigures;
using static AiSandBox.Statistics.UnitTests.TestResults;

namespace AiSandBox.Statistics.UnitTests;

/// <summary>The page of the completed series with their figures.</summary>
[TestClass]
public sealed class ListSeriesFiguresTests
{
    public required TestContext TestContext { get; init; }

    [TestMethod]
    public async Task OnlyCompletedOnesAreThereWithTheFiguresOfTheComparison()
    {
        var saved = new SavedSeries(7);
        foreach (var state in Enum.GetValues<SeriesState>().Where(state => state != SeriesState.Completed))
        {
            saved.Add(WithState(Generated(id: 10 + (long)state), state));
        }

        var handler = new ListSeriesFiguresHandler(saved, saved);
        var page = await handler.ExecuteAsync(skip: 1, take: 3, TestContext.CancellationToken);

        Assert.AreEqual(7, page.Total);
        Assert.AreSequenceEqual([6L, 5L, 4L], page.Items.Select(figures => figures.Series.Id));
        var compared = await new CompareSeriesHandler(saved).ExecuteAsync([6, 5, 4], TestContext.CancellationToken);
        foreach (var (listed, expected) in page.Items.Zip(compared.Series))
        {
            // A list has no equality of its own.
            Assert.AreSequenceEqual(expected.Losses, listed.Losses);
            Assert.AreEqual(expected with { Losses = listed.Losses }, listed);
        }

        Assert.AreEqual(6 / 7.0, page.Items[0].SuccessRate);
        page = await handler.ExecuteAsync(skip: 7, take: 3, TestContext.CancellationToken);
        Assert.IsEmpty(page.Items);
        Assert.AreEqual(7, page.Total);
    }

    /// <summary>The page is read again, so it is full and its total is right.</summary>
    [TestMethod]
    public async Task SeriesThatIsCancelledInBetweenIsReplacedByTheNextOne()
    {
        var saved = new SavedSeries(6);
        saved.CancelledAtTheirRead.UnionWith([5, 3]);

        var page = await new ListSeriesFiguresHandler(saved, saved).ExecuteAsync(
            skip: 0, take: 3, TestContext.CancellationToken);

        Assert.AreSequenceEqual([6L, 4L, 2L], page.Items.Select(figures => figures.Series.Id));
        Assert.AreEqual(4, page.Total);
        Assert.AreEqual(3, saved.ListReads);
    }

    [TestMethod]
    public async Task OtherFailureIsNotRepeated()
    {
        var saved = new SavedSeries(2) { Failure = new DatabaseNotReadyException() };

        await Assert.ThrowsExactlyAsync<DatabaseNotReadyException>(() => new ListSeriesFiguresHandler(saved, saved)
            .ExecuteAsync(skip: 0, take: 3, TestContext.CancellationToken));

        Assert.AreEqual(1, saved.ListReads);
    }

    private static SeriesResults WithState(SeriesResults results, SeriesState state) =>
        results with { Progress = results.Progress with { State = state } };

    /// <summary>Simulation with completed series, each with as many won episodes as its id and one lost.</summary>
    private sealed class SavedSeries : IListSeries, IGetSeriesResults
    {
        private readonly List<SeriesResults> series = [];

        public SavedSeries(int completed)
        {
            for (var id = 1; id <= completed; id++)
            {
                Add(Generated(id) with
                {
                    Outcomes =
                    [
                        Totals(EpisodeOutcome.ExitReached, episodes: id, steps: 3 * id, blocked: 1),
                        Totals(EpisodeOutcome.TurnLimitReached, episodes: 1, steps: 9, blocked: 2),
                    ],
                });
            }
        }

        /// <summary>The ids of series that disappear just before their results are read.</summary>
        public HashSet<long> CancelledAtTheirRead { get; } = [];

        /// <summary>Thrown for the results when it is set.</summary>
        public Exception? Failure { get; init; }

        public int ListReads { get; private set; }

        public void Add(SeriesResults results) => series.Add(results);

        public Task<SeriesList> ExecuteAsync(
            SeriesFilter filter, int skip, int take, CancellationToken cancellationToken)
        {
            ListReads++;
            Assert.IsNull(filter.Origin);
            SeriesProgress[] matching =
            [
                .. series.Select(results => results.Progress).Where(progress => filter.States!.Contains(progress.State))
                    .OrderByDescending(progress => progress.Id),
            ];
            return Task.FromResult(new SeriesList([.. matching.Skip(skip).Take(take)], matching.Length));
        }

        public Task<SeriesResults> ExecuteAsync(long seriesId, CancellationToken cancellationToken)
        {
            if (Failure is not null)
            {
                return Task.FromException<SeriesResults>(Failure);
            }

            if (CancelledAtTheirRead.Remove(seriesId))
            {
                series.RemoveAll(results => results.Progress.Id == seriesId);
            }

            return series.SingleOrDefault(results => results.Progress.Id == seriesId) is { } found
                ? Task.FromResult(found)
                : Task.FromException<SeriesResults>(new SeriesNotFoundException(seriesId));
        }
    }
}
