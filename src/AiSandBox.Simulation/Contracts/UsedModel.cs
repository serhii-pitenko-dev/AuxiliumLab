namespace AiSandBox.Simulation.Contracts;

/// <summary>The trained model that a series, a live run or the opponent of a training plays with. Its id is in the settings.</summary>
/// <param name="Name">
/// Of a series or training the current one, after the deletion of the training the last one. Of a live run the one at its start. Null only
/// when the training is missing without a deletion.
/// </param>
/// <param name="IsDeleted">Nothing new can be played with it.</param>
public sealed record UsedModel(string? Name, bool IsDeleted);
