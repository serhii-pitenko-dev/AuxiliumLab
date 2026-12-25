using AiSandBox.Api.Dtos;
using AiSandBox.UI.Web.Api;

namespace AiSandBox.UI.Web.Features.Sandbox.Player;

/// <summary>What the actor did in the turn of the shown step, up to this step.</summary>
/// <param name="Cells">The cells it passed, with the one where it began. Fewer than two: it has not moved.</param>
/// <param name="Bumps">Where it was blocked.</param>
/// <param name="Stay">The cell where it stayed.</param>
public sealed record Trail(IReadOnlyList<PositionDto> Cells, IReadOnlyList<Bump> Bumps, PositionDto? Stay)
{
    internal static readonly Trail Empty = new([], [], null);

    /// <param name="turn">The steps of one turn from its beginning.</param>
    internal static Trail From(IReadOnlyList<ViewedStepDto> turn)
    {
        if (turn.Count == 0)
        {
            return Empty;
        }

        List<PositionDto> cells = [turn[0].ActorPosition];
        List<Bump> bumps = [];
        PositionDto? stay = null;
        foreach (var step in turn)
        {
            switch (step.Result)
            {
                case StepResults.Moved:
                    cells.Add(step.GetCellAfter());
                    break;
                case StepResults.Blocked:
                    bumps.Add(new Bump(step.ActorPosition, step.Action));
                    break;
                case StepResults.Stayed:
                    stay = step.ActorPosition;
                    break;
            }
        }

        return new Trail(cells, bumps, stay);
    }
}

/// <param name="Cell">Where the actor was.</param>
/// <param name="Direction">The move that was blocked, one of <see cref="StepActions"/>.</param>
public sealed record Bump(PositionDto Cell, string Direction);
