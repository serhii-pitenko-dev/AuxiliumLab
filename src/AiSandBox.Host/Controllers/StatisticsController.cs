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
}
