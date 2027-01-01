namespace AiSandBox.UI.Web.Api;

/// <summary>Why an experiment could not get its names.</summary>
/// <param name="Name">The one that is taken. It can be made from the typed one: <c>Exits v2</c>.</param>
/// <param name="IsOfTraining">A training has it, otherwise another experiment.</param>
internal sealed record TakenExperimentName(string Name, bool IsOfTraining);
