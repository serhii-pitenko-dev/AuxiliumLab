using AiSandBox.Api.Contracts;
using Microsoft.AspNetCore.Mvc;

namespace AiSandBox.Host.Controllers;

[ApiController]
[Route("api/health")]
public sealed class HealthController : ControllerBase
{
    [HttpGet]
    public ActionResult<HealthDto> Get() => new HealthDto(HealthDto.Healthy);
}
