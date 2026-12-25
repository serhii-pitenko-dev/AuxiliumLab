using AiSandBox.Api.Dtos;
using AiSandBox.Host.LiveRuns;
using AiSandBox.Host.Series;
using AiSandBox.Simulation.Contracts;
using FluentValidation;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace AiSandBox.Host.Controllers;

// The routes have no type constraint: an id that is not a GUID is 400, not 404.
[ApiController]
[Route("api/live-runs")]
public sealed class LiveRunsController : ControllerBase
{
    [HttpPost]
    public async Task<ActionResult<LiveRunStartedDto>> Start(
        // Without a body every setting gets its default, like for an empty object.
        [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] StartLiveRunDto? body,
        [FromServices] IValidator<StartLiveRunDto> validator,
        [FromServices] IStartLiveRun startLiveRun,
        CancellationToken cancellationToken)
    {
        var dto = body ?? new StartLiveRunDto();
        validator.ValidateAndThrow(dto);

        var seed = dto.Seed ?? RandomSeed.Create();
        var id = await startLiveRun.ExecuteAsync(
            dto.ToSettings(), seed, dto.UsesRadiusOfModel(), cancellationToken);
        return CreatedAtAction(nameof(Get), new { id }, new LiveRunStartedDto(id, seed));
    }

    // Goes before the route with an id, because its segment is literal.
    [HttpGet("current")]
    public ActionResult<LiveRunDto> GetCurrent([FromServices] IGetLiveRun getLiveRun) =>
        getLiveRun.ExecuteForCurrent() is { } liveRun ? liveRun.ToDto() : NoContent();

    [HttpGet("{id}")]
    public ActionResult<LiveRunDto> Get(Guid id, [FromServices] IGetLiveRun getLiveRun) => getLiveRun.Execute(id).ToDto();

    [HttpGet("{id}/steps")]
    public ActionResult<PagedListDto<ViewedStepDto>> GetSteps(
        Guid id,
        [FromQuery] StepRangeDto query,
        [FromServices] IValidator<StepRangeDto> validator,
        [FromServices] IGetLiveRunSteps getSteps)
    {
        validator.ValidateAndThrow(query);

        var (from, take) = query.ToRange();
        return getSteps.Execute(id, from, take).ToDto();
    }

    [HttpGet("{id}/state")]
    public ActionResult<ViewedMapDto> GetState(
        Guid id,
        [FromQuery] MapAfterStepDto query,
        [FromServices] IValidator<MapAfterStepDto> validator,
        [FromServices] IGetLiveRunState getState)
    {
        validator.ValidateAndThrow(query);

        return getState.Execute(id, query.Step!.Value).ToDto();
    }

    [HttpPost("{id}/stop")]
    public async Task<IActionResult> Stop(
        Guid id,
        [FromServices] IStopLiveRun stopLiveRun,
        CancellationToken cancellationToken)
    {
        await stopLiveRun.ExecuteAsync(id, cancellationToken);
        return NoContent();
    }

    /// <summary>Host forgets the live run; one that is running after its end.</summary>
    [HttpDelete("{id}")]
    public async Task<IActionResult> Cancel(
        Guid id,
        [FromServices] ICancelLiveRun cancelLiveRun,
        CancellationToken cancellationToken)
    {
        await cancelLiveRun.ExecuteAsync(id, cancellationToken);
        return NoContent();
    }

    [HttpPost("{id}/save")]
    public async Task<ActionResult<SeriesStartedDto>> Save(
        Guid id,
        [FromServices] ISaveLiveRun saveLiveRun,
        CancellationToken cancellationToken) =>
        this.SeriesStarted(await saveLiveRun.ExecuteAsync(id, cancellationToken));
}
