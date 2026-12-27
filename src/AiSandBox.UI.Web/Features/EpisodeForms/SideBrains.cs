using AiSandBox.UI.Web.Api;

namespace AiSandBox.UI.Web.Features.EpisodeForms;

/// <summary>What the field with the brain of one side offers.</summary>
/// <param name="side">One of <see cref="AiSandBox.Api.Dtos.ActorSides"/>.</param>
/// <param name="brains">Those of the options of Host.</param>
internal sealed class SideBrains(string side, IReadOnlyList<string> brains)
{
    /// <summary>The brains without a model, then the models of this side.</summary>
    public IEnumerable<BrainChoice> GetChoices(ModelList models) =>
    [
        .. brains.Where(brain => brain != Brains.TrainedModel).Select(brain => new BrainChoice(brain)),
        .. models.Get(side).Select(model => BrainChoice.Of(model.Id)),
    ];

    /// <summary>For the closed field and for errors.</summary>
    /// <param name="choice">Null: nothing is chosen.</param>
    /// <param name="models">Those that are known.</param>
    /// <param name="nameOfUnknown">The name of a model that is not in the list, null when it is not known.</param>
    public string? GetLabel(BrainChoice? choice, ModelList models, Func<long, string?>? nameOfUnknown = null) => choice switch
    {
        null => null,
        { ModelId: null } => choice.Brain is { } brain ? NameTexts.GetBrain(brain) : null,
        { ModelId: { } id } => models.Find(id, side) is { } model
            ? ModelList.GetLabel(model)
            : nameOfUnknown?.Invoke(id) ?? $"Model {id}",
    };

    /// <param name="choice">Null: nothing is chosen.</param>
    /// <param name="models">Those that are known.</param>
    /// <param name="refuseModel">What the server said about a model.</param>
    /// <param name="refuseBrain">The same about a brain without a model.</param>
    public string? GetError(
        BrainChoice? choice, ModelList models, Func<long?, string?> refuseModel, Func<string?, string?> refuseBrain)
    {
        var error = choice switch
        {
            // Host has the last word while the models are not known.
            { ModelId: { } id } => models.IsAvailable && models.Find(id, side) is null
                ? "This model cannot be chosen, or no longer."
                : refuseModel(id),
            _ when GetChoices(models).Contains(choice) => refuseBrain(choice!.Brain),
            _ => $"Must be one of: {string.Join(", ", GetChoices(models).Select(brain => GetLabel(brain, models)))}.",
        };

        // With the reason why no model can be chosen, which the error would replace.
        return error is null ? null : $"{error} {models.Hint}".TrimEnd();
    }
}
