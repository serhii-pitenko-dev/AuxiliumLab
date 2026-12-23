using AiSandBox.Api.Dtos;

namespace AiSandBox.UI.Web.Features.Sandbox.Player;

internal static class ViewedSteps
{
    /// <summary>Where the actor is after its step.</summary>
    public static PositionDto GetCellAfter(this ViewedStepDto step) =>
        step.Changes.FirstOrDefault(change => change.Id == step.Actor)?.To ?? step.ActorPosition;
}
