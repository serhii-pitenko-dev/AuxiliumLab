using System.Globalization;
using AiSandBox.Api.Dtos;
using AiSandBox.SharedKernel;
using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Host.Series;

/// <summary>The steps of a recording or a live run, in pieces.</summary>
internal static class StepMapping
{
    /// <summary>The DTO must be valid.</summary>
    public static StepRange ToRange(this StepRangeDto dto) => new()
    {
        From = dto.From ?? StepLimits.MinFrom,
        Before = dto.Before,
        Take = dto.Take ?? StepLimits.MaxTake,
        Actor = dto.Actor is null ? null : FindActorId(dto.Actor),
    };

    /// <summary>Null when the text is neither hero nor a possible id.</summary>
    public static ActorId? FindActorId(string actor)
    {
        if (string.Equals(actor, StepRangeDto.Hero, StringComparison.OrdinalIgnoreCase))
        {
            return StepRange.Hero;
        }

        return int.TryParse(actor, NumberStyles.None, CultureInfo.InvariantCulture, out var id) && id > 0 ? new ActorId(id) : null;
    }

    public static PagedListDto<ViewedStepDto> ToDto(this StepPage page) => new([.. page.Items.Select(ToDto)], page.Total);

    public static ViewedMapDto ToDto(this ViewedState viewed) =>
        new(
            viewed.State.Width,
            viewed.State.Height,
            viewed.State.Objects.ToDto(),
            ToDto(viewed.Visible),
            ToDto(viewed.Explored),
            ToDto(viewed.EnemyView),
            [.. viewed.Actors.Select(ToDto)]);

    private static ViewedStepDto ToDto(ViewedStep step) => new(
        step.Number,
        step.Turn,
        step.ActorId.Value,
        ToDto(step.ActorPosition),
        RecordingMapping.ToName(step.Action),
        RecordingMapping.ToLowerCase(step.Result),
        [.. step.Changes.Select(change => new ObjectShiftDto(change.ObjectId, ToDto(change.From), ToDto(change.To)))],
        ToDto(step.Visible),
        ToDto(step.NewlySeen),
        ToDto(step.EnemyView),
        step.Probabilities?.ToArray());

    private static ViewedActorDto ToDto(EpisodeActor actor) =>
        new(actor.Id.Value, actor.Side.ToString(), actor.Number, actor.HasModel);

    private static EnemyViewDto? ToDto(EnemyView? view) =>
        view is null ? null : new EnemyViewDto(ToDto(view.Cells)!, view.SeesWholeMap, view.SeesHero);

    private static CellRunDto[]? ToDto(IReadOnlyList<CellRun>? runs) =>
        runs is null ? null : [.. runs.Select(run => new CellRunDto(run.Y, run.From, run.To))];

    private static PositionDto ToDto(Position position) => new(position.X, position.Y);
}
