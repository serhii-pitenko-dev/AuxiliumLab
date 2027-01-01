namespace AiSandBox.UI.Web.Features.Training.Start;

/// <summary>A start that was accepted.</summary>
/// <param name="Id">Of the training, or of the experiment.</param>
/// <param name="Name">Given or made by Host.</param>
/// <param name="Variants">The number of trainings of an experiment. Null: it is one training.</param>
internal sealed record StartedRun(long Id, string Name, int? Variants);
