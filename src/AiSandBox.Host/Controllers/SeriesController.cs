using AiSandBox.Api.Dtos;
using AiSandBox.Host.Series;
using AiSandBox.Host.Validation;
using AiSandBox.Simulation.Contracts;
using FluentValidation;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace AiSandBox.Host.Controllers;

// The routes have no type constraint: an id that is not a number is 400, not 404.
[ApiController]
[Route("api/series")]
public sealed class SeriesController : ControllerBase
{
    /// <summary>A repeated request with the same header <c>Idempotency-Key</c> answers with the series of the first one.</summary>
    [HttpPost]
    public async Task<ActionResult<SeriesStartedDto>> Start(
        // Without a body the answer names the missing field, like for an empty object.
        [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] StartSeriesDto? body,
        [FromServices] IValidator<StartSeriesDto> validator,
        [FromServices] IStartSeries startSeries,
        CancellationToken cancellationToken)
    {
        var dto = body ?? new StartSeriesDto();
        validator.ValidateAndThrow(dto);

        var requestKey = RequestKeyHeader.Read(Request.Headers);
        var command = dto.ToCommand(dto.Seed ?? RandomSeed.Create(), requestKey);
        return this.SeriesStarted(await startSeries.ExecuteAsync(command, cancellationToken));
    }

    [HttpGet]
    public async Task<ActionResult<PagedListDto<SeriesDto>>> List(
        [FromQuery] PageDto page,
        [FromQuery] SeriesFilterDto filter,
        [FromServices] IValidator<PageDto> pageValidator,
        [FromServices] IValidator<SeriesFilterDto> filterValidator,
        [FromServices] IListSeries listSeries,
        CancellationToken cancellationToken)
    {
        pageValidator.ValidateAndThrow(page);
        filterValidator.ValidateAndThrow(filter);

        var series = await listSeries.ExecuteAsync(filter.ToFilter(), page.Skip, page.Take, cancellationToken);
        return new PagedListDto<SeriesDto>([.. series.Items.Select(progress => progress.ToDto())], series.Total);
    }

    /// <summary>All series of the list with this filter at one moment, the highest id first.</summary>
    [HttpGet("ids")]
    public async Task<ActionResult<IReadOnlyList<ListedRowDto>>> ListIds(
        [FromQuery] SeriesFilterDto filter,
        [FromServices] IValidator<SeriesFilterDto> validator,
        [FromServices] IListSeriesIds listIds,
        CancellationToken cancellationToken)
    {
        validator.ValidateAndThrow(filter);

        var series = await listIds.ExecuteAsync(filter.ToFilter(), cancellationToken);
        return series.Select(item => item.ToDto()).ToArray();
    }

    [HttpGet("{id}")]
    public async Task<ActionResult<SeriesDto>> Get(
        long id,
        [FromServices] IGetSeries getSeries,
        CancellationToken cancellationToken) => (await getSeries.ExecuteAsync(id, cancellationToken)).ToDto();

    [HttpPost("{id}/stop")]
    public async Task<IActionResult> Stop(
        long id,
        [FromServices] IStopSeries stopSeries,
        CancellationToken cancellationToken)
    {
        await stopSeries.ExecuteAsync(id, cancellationToken);
        return NoContent();
    }

    [HttpPost("stop")]
    public async Task<IActionResult> StopAll(
        [FromServices] IStopAllSeries stopAllSeries,
        CancellationToken cancellationToken)
    {
        await stopAllSeries.ExecuteAsync(cancellationToken);
        return NoContent();
    }

    [HttpPost("{id}/resume")]
    public async Task<IActionResult> Resume(
        long id,
        [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] ResumeSeriesDto? body,
        [FromServices] IValidator<ResumeSeriesDto> validator,
        [FromServices] IResumeSeries resumeSeries,
        CancellationToken cancellationToken)
    {
        var dto = body ?? new ResumeSeriesDto();
        validator.ValidateAndThrow(dto);

        await resumeSeries.ExecuteAsync(id, dto.Threads, cancellationToken);
        return NoContent();
    }

    [HttpDelete("{id}")]
    public async Task<IActionResult> Cancel(
        long id,
        [FromServices] ICancelSeries cancelSeries,
        CancellationToken cancellationToken)
    {
        await cancelSeries.ExecuteAsync(id, cancellationToken);
        return NoContent();
    }
}
