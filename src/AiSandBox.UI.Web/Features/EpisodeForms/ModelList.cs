using AiSandBox.Api.Dtos;

namespace AiSandBox.UI.Web.Features.EpisodeForms;

/// <summary>The trained models that can be chosen, as a page knows them, for all its forms.</summary>
public sealed class ModelList
{
    private bool hasFailed;

    /// <summary>The newest first.</summary>
    internal IReadOnlyList<ModelDto> Items { get; private set; } = [];

    /// <summary>They have been read. The forms work without them too, with the other brains.</summary>
    internal bool IsAvailable { get; private set; }

    /// <summary>Why no model can be chosen, null when it is not because of a failure.</summary>
    internal string? Hint => hasFailed ? "Trained models are not available: the database cannot be used now." : null;

    internal ModelDto? Find(long? id) => Items.FirstOrDefault(model => model.Id == id);

    internal void Show(IReadOnlyList<ModelDto> models)
    {
        Items = models;
        IsAvailable = true;
        hasFailed = false;
    }

    internal void ReportFailure() => hasFailed = !IsAvailable;

    /// <summary>The name, and a mark when the training of the model has failed after a finished stage.</summary>
    internal static string GetLabel(ModelDto model) => model.TrainingFailed ? $"{model.Name} (training failed)" : model.Name;
}
