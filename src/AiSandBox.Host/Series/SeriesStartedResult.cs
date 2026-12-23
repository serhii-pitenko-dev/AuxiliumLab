using AiSandBox.Api.Dtos;
using AiSandBox.Host.Controllers;
using AiSandBox.Simulation.Contracts;
using Microsoft.AspNetCore.Mvc;

namespace AiSandBox.Host.Series;

internal static class SeriesStartedResult
{
    /// <summary>201 for a new series, 200 for one that an earlier request has created.</summary>
    public static ObjectResult SeriesStarted(this ControllerBase controller, StartedSeries started)
    {
        var dto = new SeriesStartedDto(started.Id, started.Seed);
        return started.Created
            ? controller.CreatedAtAction(nameof(SeriesController.Get), "Series", new { id = started.Id }, dto)
            : controller.Ok(dto);
    }
}
