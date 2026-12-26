using AiSandBox.Api.Dtos;
using AiSandBox.SharedKernel;
using AiSandBox.UI.Web.Api;

namespace AiSandBox.UI.Web.Features.Statistics;

/// <summary>The figures of several series side by side.</summary>
/// <param name="seriesIds">At least <paramref name="minSeries"/> series.</param>
/// <param name="api">The API.</param>
/// <param name="reader">Reads it.</param>
/// <param name="minSeries">With fewer there is nothing to read.</param>
internal sealed class Comparison(IReadOnlyList<long> seriesIds, IApiClient api, ApiReader reader, int minSeries = 2)
{
    /// <summary>From the earliest to the latest, in whatever order they were chosen. Without those that are gone.</summary>
    public IReadOnlyList<long> SeriesIds { get; private set; } = [.. seriesIds.Order()];

    /// <summary>Null before the first answer, and when too few series are left.</summary>
    public SeriesComparisonDto? Answer { get; private set; }

    public bool HasTooFewSeries => SeriesIds.Count < minSeries;

    /// <summary>Reads the figures. When series no longer exist, the rest is compared.</summary>
    /// <param name="reportGone">Gets the series that no longer exist.</param>
    /// <param name="cancellationToken">Ends the read.</param>
    /// <exception cref="ApiException">The figures could not be read. The earlier ones are still there.</exception>
    public async Task ReadAsync(Action<IReadOnlyList<long>> reportGone, CancellationToken cancellationToken)
    {
        while (!HasTooFewSeries)
        {
            try
            {
                Answer = await reader.ReadAsync(
                    token => api.GetFiguresAsync(SeriesIds, token), ApiReader.FiguresLimit, cancellationToken);
                return;
            }
            catch (ApiException exception) when (exception.Code == ErrorCodes.SeriesNotFound)
            {
                // The answer does not say which one.
                var gone = await FindGoneAsync(cancellationToken);
                if (gone.Count == 0)
                {
                    throw;
                }

                SeriesIds = [.. SeriesIds.Except(gone)];
                reportGone(gone);
            }
        }

        Answer = null;
    }

    private async Task<IReadOnlyList<long>> FindGoneAsync(CancellationToken cancellationToken)
    {
        List<long> gone = [];
        foreach (var id in SeriesIds)
        {
            try
            {
                await reader.ReadAsync(token => api.GetSeriesAsync(id, token), cancellationToken);
            }
            catch (ApiException exception) when (exception.Code == ErrorCodes.SeriesNotFound)
            {
                gone.Add(id);
            }
        }

        return gone;
    }
}
