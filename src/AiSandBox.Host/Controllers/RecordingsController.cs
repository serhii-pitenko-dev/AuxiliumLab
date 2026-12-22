using AiSandBox.Api.Dtos;
using AiSandBox.Host.Series;
using AiSandBox.Simulation.Contracts;
using FluentValidation;
using Microsoft.AspNetCore.Mvc;

namespace AiSandBox.Host.Controllers;

// The routes have no type constraint: an id or a number that cannot be read is 400, not 404.
[ApiController]
[Route("api/series/{id}/recordings")]
public sealed class RecordingsController : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<RecordingListDto>> List(
        long id,
        [FromQuery] PageDto page,
        [FromServices] IValidator<PageDto> validator,
        [FromServices] IListRecordings listRecordings,
        CancellationToken cancellationToken)
    {
        validator.ValidateAndThrow(page);

        return (await listRecordings.ExecuteAsync(id, page.Skip, page.Take, cancellationToken)).ToDto();
    }

    [HttpGet("{number}")]
    public async Task<ActionResult<RecordingDto>> Get(
        long id,
        int number,
        [FromServices] IGetRecording getRecording,
        CancellationToken cancellationToken) =>
        (await getRecording.ExecuteAsync(id, number, cancellationToken)).ToDto();

    [HttpDelete]
    public async Task<IActionResult> Delete(
        long id,
        [FromServices] IDeleteRecordings deleteRecordings,
        CancellationToken cancellationToken)
    {
        await deleteRecordings.ExecuteAsync(id, cancellationToken);
        return NoContent();
    }
}
