using AiSandBox.Api.Dtos;
using AiSandBox.Simulation.Contracts;
using Microsoft.AspNetCore.Mvc;

namespace AiSandBox.Host.Controllers;

[ApiController]
[Route("api/models")]
public sealed class ModelsController : ControllerBase
{
    /// <summary>All trained models that can be chosen as a brain, the highest id first.</summary>
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<ModelDto>>> List(
        [FromServices] IListModels listModels,
        CancellationToken cancellationToken) =>
        (await listModels.ExecuteAsync(cancellationToken))
            .Select(model => new ModelDto(
                model.Id,
                model.Name,
                model.Side.ToString(),
                model.VisionRadius,
                model.SeesEnemies,
                model.TrainingFailed))
            .ToArray();
}
