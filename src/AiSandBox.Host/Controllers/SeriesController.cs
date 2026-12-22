using System.Security.Cryptography;
using AiSandBox.Api.Dtos;
using AiSandBox.Host.Series;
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

        var seed = dto.Seed ?? BitConverter.ToInt64(RandomNumberGenerator.GetBytes(sizeof(long)));
        var id = await startSeries.ExecuteAsync(
            new StartSeriesCommand(dto.ToSettings(), seed, dto.Threads), cancellationToken);
        return CreatedAtAction(nameof(Get), new { id }, new SeriesStartedDto(id, seed));
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<SeriesDto>>> List(
        [FromQuery] ListSeriesDto page,
        [FromServices] IValidator<ListSeriesDto> validator,
        [FromServices] IListSeries listSeries,
        CancellationToken cancellationToken)
    {
        validator.ValidateAndThrow(page);

        var series = await listSeries.ExecuteAsync(page.Skip, page.Take, cancellationToken);
        return series.Select(progress => progress.ToDto()).ToArray();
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
