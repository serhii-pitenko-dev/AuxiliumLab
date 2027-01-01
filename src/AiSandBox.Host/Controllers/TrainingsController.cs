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
[Route("api/trainings")]
public sealed class TrainingsController : ControllerBase
{
    /// <summary>A repeated request with the same header <c>Idempotency-Key</c> answers with the training of the first one.</summary>
    [HttpPost]
    public async Task<ActionResult<TrainingStartedDto>> Start(
        // Without a body every setting gets its default, like for an empty object.
        [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] StartTrainingDto? body,
        [FromServices] IValidator<StartTrainingDto> validator,
        [FromServices] IStartTraining startTraining,
        CancellationToken cancellationToken)
    {
        var dto = body ?? new StartTrainingDto();
        validator.ValidateAndThrow(dto);

        var command = dto.ToCommand(dto.Seed ?? RandomSeed.Create(), RequestKeyHeader.Read(Request.Headers));
        var started = await startTraining.ExecuteAsync(command, cancellationToken);
        var answer = new TrainingStartedDto(started.Id, started.Name, started.Seed);
        return started.Created ? CreatedAtAction(nameof(Get), new { id = started.Id }, answer) : answer;
    }

    /// <summary>The highest id first.</summary>
    [HttpGet]
    public async Task<ActionResult<PagedListDto<TrainingSummaryDto>>> List(
        [FromQuery] PageDto page,
        [FromServices] IValidator<PageDto> validator,
        [FromServices] IListTrainings listTrainings,
        CancellationToken cancellationToken)
    {
        validator.ValidateAndThrow(page);

        var trainings = await listTrainings.ExecuteAsync(page.Skip, page.Take, cancellationToken);
        return new PagedListDto<TrainingSummaryDto>(
            [.. trainings.Items.Select(training => training.ToDto())], trainings.Total);
    }

    /// <summary>All trainings at one moment, the highest id first.</summary>
    [HttpGet("ids")]
    public async Task<ActionResult<IReadOnlyList<ListedRowDto>>> ListIds(
        [FromServices] IListTrainingIds listIds, CancellationToken cancellationToken)
    {
        var trainings = await listIds.ExecuteAsync(cancellationToken);
        return trainings.Select(training => training.ToDto()).ToArray();
    }

    /// <summary>The stages for a new training with these settings on a map of this size. Needs neither the database nor the trainer.</summary>
    [HttpGet("proposed-stages")]
    public ActionResult<IReadOnlyList<ProposedStageDto>> ProposeStages(
        [FromQuery] ProposedStagesQueryDto query,
        [FromServices] IValidator<ProposedStagesQueryDto> validator)
    {
        validator.ValidateAndThrow(query);

        var settings = query.ToSettings();
        ProposedStageDto[] stages =
        [
            .. ProposedStages.Create(query.Width!.Value, query.Height!.Value, settings)
                .Select(stage => stage.ToDto(settings.GetEnemyCount(stage))),
        ];
        return stages;
    }

    [HttpGet("{id}")]
    public async Task<ActionResult<TrainingDto>> Get(
        long id,
        [FromServices] IGetTraining getTraining,
        CancellationToken cancellationToken) => (await getTraining.ExecuteAsync(id, cancellationToken)).ToDto();

    /// <summary>The points of the charts with a higher number than <c>after</c>, in their order. An answer without items is no error.</summary>
    [HttpGet("{id}/points")]
    public async Task<ActionResult<IReadOnlyList<TrainingPointDto>>> GetPoints(
        long id,
        [FromQuery] TrainingPointsQueryDto query,
        [FromServices] IValidator<TrainingPointsQueryDto> validator,
        [FromServices] IGetTrainingPoints getPoints,
        CancellationToken cancellationToken)
    {
        validator.ValidateAndThrow(query);

        TrainingPointDto[] points =
        [
            .. (await getPoints.ExecuteAsync(id, query.After, cancellationToken)).Select(point => point.ToDto()),
        ];
        return points;
    }

    [HttpPut("{id}/name")]
    public async Task<IActionResult> Rename(
        long id,
        // Without a body the answer names the missing field, like for an empty object.
        [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] RenameTrainingDto? body,
        [FromServices] IValidator<RenameTrainingDto> validator,
        [FromServices] IRenameTraining renameTraining,
        CancellationToken cancellationToken)
    {
        var dto = body ?? new RenameTrainingDto();
        validator.ValidateAndThrow(dto);

        await renameTraining.ExecuteAsync(id, dto.Name!, cancellationToken);
        return NoContent();
    }

    /// <summary>Deletes the training and its model; a running one is ended first.</summary>
    [HttpDelete("{id}")]
    public async Task<IActionResult> Cancel(
        long id,
        [FromServices] ICancelTraining cancelTraining,
        CancellationToken cancellationToken)
    {
        await cancelTraining.ExecuteAsync(id, cancellationToken);
        return NoContent();
    }
}
