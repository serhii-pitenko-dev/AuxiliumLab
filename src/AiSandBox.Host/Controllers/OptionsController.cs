using AiSandBox.Api.Dtos;
using AiSandBox.Simulation.Contracts;
using Microsoft.AspNetCore.Mvc;

namespace AiSandBox.Host.Controllers;

/// <summary>The same constants and defaults that the validators and the mapping of the requests use.</summary>
[ApiController]
[Route("api/options")]
public sealed class OptionsController : ControllerBase
{
    [HttpGet]
    public ActionResult<OptionsDto> Get(
        [FromServices] ProcessorCount processors,
        [FromServices] IGetDefaultThreads getDefaultThreads)
    {
        var defaults = new LiveRunSettings();
        return new OptionsDto
        {
            Processors = processors.Value,
            // A request cannot name a model yet, so this brain cannot be chosen (spec 0013, plan task T-7).
            Brains = [.. Enum.GetNames<BrainKind>().Where(brain => brain != nameof(BrainKind.TrainedModel))],
            DefaultBrain = defaults.ActorBrain.ToString(),
            Episodes = new LimitsDto(SeriesLimits.MinEpisodes, SeriesLimits.MaxEpisodes, Default: null),
            Width = new LimitsDto(EpisodeLimits.MinWidth, EpisodeLimits.MaxWidth, defaults.Map.Width),
            Height = new LimitsDto(EpisodeLimits.MinHeight, EpisodeLimits.MaxHeight, defaults.Map.Height),
            BlockSharePercent = new LimitsDto(
                EpisodeLimits.MinBlockSharePercent, EpisodeLimits.MaxBlockSharePercent, defaults.Map.BlockSharePercent),
            MaxTurns = new LimitsDto(EpisodeLimits.MinTurns, EpisodeLimits.MaxTurns, defaults.MaxTurns),
            ActorSpeed = new LimitsDto(EpisodeLimits.MinActorSpeed, EpisodeLimits.MaxActorSpeed, defaults.ActorSpeed),
            VisionRadius = new LimitsDto(
                EpisodeLimits.MinVisionRadius, EpisodeLimits.MaxVisionRadius, defaults.VisionRadius),
            Threads = new LimitsDto(SeriesLimits.MinThreads, processors.Value, getDefaultThreads.Execute()),
            Recording = new RecordingOptionsDto
            {
                Outcomes = Enum.GetNames<EpisodeOutcome>(),
                Steps = new LimitsDto(RecordingLimits.MinSteps, RecordingLimits.MaxSteps, Default: null),
                Path = new LimitsDto(RecordingLimits.MinPath, RecordingLimits.MaxPath, Default: null),
                PathDecimals = RecordingLimits.PathDecimals,
                Maximum = new LimitsDto(
                    RecordingLimits.MinMaximum, RecordingLimits.MaxMaximum, new RecordingSettings().Maximum),
            },
        };
    }
}
