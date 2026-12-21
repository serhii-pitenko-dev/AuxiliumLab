using AiSandBox.Api.Dtos;
using AiSandBox.Host.Health;
using Microsoft.AspNetCore.Mvc;

namespace AiSandBox.Host.Controllers;

[ApiController]
[Route("api/health")]
public sealed class HealthController(DatabaseHealthCheck databaseHealthCheck) : ControllerBase
{
    [HttpGet]
    public ActionResult<HealthDto> Get() => new HealthDto(HealthDto.Healthy);

    [HttpGet("database")]
    public async Task<ActionResult<HealthDto>> GetDatabase(CancellationToken cancellationToken) =>
        await databaseHealthCheck.IsHealthyAsync(cancellationToken)
            ? new HealthDto(HealthDto.Healthy)
            : StatusCode(StatusCodes.Status503ServiceUnavailable, new HealthDto(HealthDto.Unhealthy));
}
