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

    /// <summary>All recordings of the series at one moment, by episode number.</summary>
    [HttpGet("ids")]
    public async Task<ActionResult<IReadOnlyList<ListedRowDto>>> ListIds(
        long id,
        [FromServices] IListRecordingIds listIds,
        CancellationToken cancellationToken)
    {
        var episodes = await listIds.ExecuteAsync(id, cancellationToken);
        return episodes.Select(episode => new ListedRowDto(episode, Name: null, State: null)).ToArray();
    }

    [HttpGet("{number}")]
    public async Task<ActionResult<RecordingDto>> Get(
        long id,
        int number,
        [FromServices] IGetRecording getRecording,
        CancellationToken cancellationToken) =>
        (await getRecording.ExecuteAsync(id, number, cancellationToken)).ToDto();

    [HttpGet("{number}/steps")]
    public async Task<ActionResult<PagedListDto<ViewedStepDto>>> GetSteps(
        long id,
        int number,
        [FromQuery] StepRangeDto query,
        [FromServices] IValidator<StepRangeDto> validator,
        [FromServices] IGetRecordingSteps getSteps,
        CancellationToken cancellationToken)
    {
        validator.ValidateAndThrow(query);

        return (await getSteps.ExecuteAsync(id, number, query.ToRange(), cancellationToken)).ToDto();
    }

    [HttpGet("{number}/state")]
    public async Task<ActionResult<ViewedMapDto>> GetState(
        long id,
        int number,
        [FromQuery] MapAfterStepDto query,
        [FromServices] IValidator<MapAfterStepDto> validator,
        [FromServices] IGetRecordingState getState,
        CancellationToken cancellationToken)
    {
        validator.ValidateAndThrow(query);

        var step = new RecordingStep(id, number, query.Step!.Value);
        return (await getState.ExecuteAsync(step, cancellationToken)).ToDto();
    }

    [HttpDelete]
    public async Task<IActionResult> Delete(
        long id,
        [FromServices] IDeleteRecordings deleteRecordings,
        CancellationToken cancellationToken)
    {
        await deleteRecordings.ExecuteAsync(id, cancellationToken);
        return NoContent();
    }

    [HttpDelete("{number}")]
    public async Task<IActionResult> DeleteOne(
        long id,
        int number,
        [FromServices] IDeleteRecording deleteRecording,
        CancellationToken cancellationToken)
    {
        await deleteRecording.ExecuteAsync(id, number, cancellationToken);
        return NoContent();
    }
}
