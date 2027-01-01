using AiSandBox.Api.Dtos;
using AiSandBox.Host.Series;
using AiSandBox.Statistics.Contracts;
using FluentValidation;
using Microsoft.AspNetCore.Mvc;

namespace AiSandBox.Host.Controllers;

[ApiController]
[Route("api/statistics")]
public sealed class StatisticsController : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<SeriesComparisonDto>> Compare(
        [FromQuery] CompareSeriesDto query,
        [FromServices] IValidator<CompareSeriesDto> validator,
        [FromServices] ICompareSeries compareSeries,
        CancellationToken cancellationToken)
    {
        validator.ValidateAndThrow(query);

        return (await compareSeries.ExecuteAsync(query.SeriesId!, cancellationToken)).ToDto();
    }

    /// <summary>The completed series, the highest id first.</summary>
    [HttpGet("series")]
    public async Task<ActionResult<PagedListDto<SeriesFiguresDto>>> List(
        [FromQuery] PageDto page,
        [FromServices] IValidator<PageDto> validator,
        [FromServices] IListSeriesFigures listFigures,
        CancellationToken cancellationToken)
    {
        validator.ValidateAndThrow(page);

        return (await listFigures.ExecuteAsync(page.Skip, page.Take, cancellationToken)).ToDto();
    }

    /// <summary>All completed series at one moment, the highest id first.</summary>
    [HttpGet("series/ids")]
    public async Task<ActionResult<IReadOnlyList<ListedRowDto>>> ListIds(
        [FromServices] IListFiguresIds listIds, CancellationToken cancellationToken)
    {
        var series = await listIds.ExecuteAsync(cancellationToken);
        return series.Select(item => item.ToDto()).ToArray();
    }
}
