using AiSandBox.Api.Dtos;
using AiSandBox.SharedKernel;
using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Host.Series;

/// <summary>The steps of a recording or a live run, in pieces.</summary>
internal static class StepMapping
{
    /// <summary>The DTO must be valid.</summary>
    public static (int From, int Take) ToRange(this StepRangeDto dto) =>
        (dto.From ?? StepLimits.MinFrom, dto.Take ?? StepLimits.MaxTake);

    public static PagedListDto<ViewedStepDto> ToDto(this StepPage page) => new([.. page.Items.Select(ToDto)], page.Total);

    private static ViewedStepDto ToDto(ViewedStep step) => new(
        step.Number,
        step.Turn,
        step.ActorId.Value,
        ToDto(step.ActorPosition),
        RecordingMapping.ToLowerCase(step.Action),
        RecordingMapping.ToLowerCase(step.Result),
        [.. step.Changes.Select(change => new ObjectShiftDto(change.ObjectId, ToDto(change.From), ToDto(change.To)))]);

    private static PositionDto ToDto(Position position) => new(position.X, position.Y);
}
