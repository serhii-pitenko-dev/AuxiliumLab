using AiSandBox.Api.Dtos;
using AiSandBox.Host.Series;
using AiSandBox.Host.Trainings;
using AiSandBox.Host.Validation;
using AiSandBox.Simulation.Contracts;
using FluentValidation;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace AiSandBox.Host.Controllers;

// The routes have no type constraint: an id that is not a number is 400, not 404.
[ApiController]
[Route("api/experiments")]
public sealed class ExperimentsController : ControllerBase
{
    /// <summary>
    /// Starts all trainings of the experiment or none. A repeated request with the same header <c>Idempotency-Key</c> answers with
    /// the experiment of the first one.
    /// </summary>
    [HttpPost]
    public async Task<ActionResult<ExperimentStartedDto>> Start(
        // Without a body the answer names the missing fields, like for an empty object.
        [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] StartExperimentDto? body,
        [FromServices] IValidator<StartExperimentDto> validator,
        [FromServices] IStartExperiment startExperiment,
        CancellationToken cancellationToken)
    {
        var dto = body ?? new StartExperimentDto();
        validator.ValidateAndThrow(dto);

        var command = dto.ToCommand(dto.Training?.Seed ?? RandomSeed.Create(), RequestKeyHeader.Read(Request.Headers));
        var started = await startExperiment.ExecuteAsync(command, cancellationToken);
        var answer = new ExperimentStartedDto(started.Id, started.Name, started.Seed);
        return started.Created ? CreatedAtAction(nameof(Get), new { id = started.Id }, answer) : answer;
    }

    /// <summary>The newest first.</summary>
    [HttpGet]
    public async Task<ActionResult<PagedListDto<ExperimentSummaryDto>>> List(
        [FromQuery] PageDto page,
        [FromServices] IValidator<PageDto> validator,
        [FromServices] IListExperiments listExperiments,
        CancellationToken cancellationToken)
    {
        validator.ValidateAndThrow(page);

        var experiments = await listExperiments.ExecuteAsync(page.Skip, page.Take, cancellationToken);
        return new PagedListDto<ExperimentSummaryDto>(
            [.. experiments.Items.Select(experiment => experiment.ToDto())], experiments.Total);
    }

    /// <summary>The experiment and all its trainings at one moment.</summary>
    [HttpGet("{id}")]
    public async Task<ActionResult<ExperimentDto>> Get(
        long id,
        [FromServices] IGetExperiment getExperiment,
        CancellationToken cancellationToken) => (await getExperiment.ExecuteAsync(id, cancellationToken)).ToDto();

    /// <summary>Deletes the trainings that wait or run and keeps the others. Without one the experiment is deleted too.</summary>
    [HttpPost("{id}/stop")]
    public async Task<IActionResult> Stop(
        long id,
        [FromServices] IStopExperiment stopExperiment,
        CancellationToken cancellationToken)
    {
        await stopExperiment.ExecuteAsync(id, cancellationToken);
        return NoContent();
    }

    /// <summary>Deletes the experiment with all its trainings and their models; a running one is ended first.</summary>
    [HttpDelete("{id}")]
    public async Task<IActionResult> Delete(
        long id,
        [FromServices] IDeleteExperiment deleteExperiment,
        CancellationToken cancellationToken)
    {
        await deleteExperiment.ExecuteAsync(id, cancellationToken);
        return NoContent();
    }
}
