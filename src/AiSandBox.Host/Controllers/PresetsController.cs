using AiSandBox.Api.Dtos;
using AiSandBox.Host.Presets;
using AiSandBox.Host.Series;
using AiSandBox.Simulation.Contracts;
using FluentValidation;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace AiSandBox.Host.Controllers;

// The routes have no type constraint: an id that is not a number is 400, not 404.
[ApiController]
[Route("api/presets")]
public sealed class PresetsController : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<PresetDto>>> List(
        [FromServices] IListPresets listPresets,
        CancellationToken cancellationToken) =>
        (await listPresets.ExecuteAsync(cancellationToken)).Select(preset => preset.ToDto()).ToArray();

    [HttpPost]
    public async Task<ActionResult<PresetDto>> Save(
        // Without a body the answer names the missing field, like for an empty object.
        [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] SavePresetDto? body,
        [FromServices] IValidator<SavePresetDto> validator,
        [FromServices] ISavePreset savePreset,
        CancellationToken cancellationToken)
    {
        var dto = body ?? new SavePresetDto();
        validator.ValidateAndThrow(dto);

        var added = await savePreset.ExecuteAsync(
            dto.Name!,
            dto.ToSettings(),
            dto.UsesRadiusOfModel(),
            dto.UsesRadiusOfEnemyModel(),
            cancellationToken);

        // Without a location: a preset has no address of its own.
        var preset = new Preset(added.Id, dto.Name!, added.Settings, added.ModelName, added.EnemyModelName);
        return StatusCode(StatusCodes.Status201Created, preset.ToDto());
    }

    [HttpDelete("{id}")]
    public async Task<IActionResult> Delete(
        long id,
        [FromServices] IDeletePreset deletePreset,
        CancellationToken cancellationToken)
    {
        await deletePreset.ExecuteAsync(id, cancellationToken);
        return NoContent();
    }
}
