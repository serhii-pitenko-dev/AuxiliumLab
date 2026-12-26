using AiSandBox.Api.Dtos;

namespace AiSandBox.UI.Web.Features.EpisodeForms;

/// <summary>The trained models that can be chosen, as a page knows them, for all its forms.</summary>
public sealed class ModelList
{
    private IReadOnlyList<ModelDto> items = [];
    private bool hasFailed;

    /// <summary>They have been read. The forms work without them too, with the other brains.</summary>
    internal bool IsAvailable { get; private set; }

    /// <summary>Why no model can be chosen, null when it is not because of a failure.</summary>
    internal string? Hint => hasFailed ? "Trained models are not available: the database cannot be used now." : null;

    /// <summary>Those that can play this side, the newest first.</summary>
    /// <param name="side">One of <see cref="ActorSides"/>.</param>
    internal IEnumerable<ModelDto> Get(string side) => items.Where(model => model.Side == side);

    /// <summary>Two models can have the same id, one for each side.</summary>
    internal ModelDto? Find(long? id, string side) => Get(side).FirstOrDefault(model => model.Id == id);

    internal void Show(IReadOnlyList<ModelDto> models)
    {
        items = models;
        IsAvailable = true;
        hasFailed = false;
    }

    internal void ReportFailure() => hasFailed = !IsAvailable;

    /// <summary>
    /// The name, with marks when the training of the model has failed after a finished stage, and when it does not see enemies.
    /// </summary>
    internal static string GetLabel(ModelDto model)
    {
        string?[] marks = [model.TrainingFailed ? "training failed" : null, model.SeesEnemies ? null : SeesNoEnemies];
        var given = string.Join(", ", marks.OfType<string>());
        return given is "" ? model.Name : $"{model.Name} ({given})";
    }

    /// <summary>Of a model from a training without enemies.</summary>
    internal const string SeesNoEnemies = "does not see enemies";
}
