using AiSandBox.UI.Web.Api;

namespace AiSandBox.UI.Web.Features.EpisodeForms;

/// <summary>A value of the field <em>Brain</em>: a brain of Host, or a trained model.</summary>
/// <param name="Brain">Null only when a request can have no brain.</param>
/// <param name="ModelId">Only with <see cref="Brains.TrainedModel"/>.</param>
internal sealed record BrainChoice(string? Brain, long? ModelId = null)
{
    public static BrainChoice Of(long modelId) => new(Brains.TrainedModel, modelId);
}
