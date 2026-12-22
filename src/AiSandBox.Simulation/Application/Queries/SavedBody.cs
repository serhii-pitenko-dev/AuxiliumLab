namespace AiSandBox.Simulation.Application.Queries;

/// <summary>The body of a recording or a ready map as it is saved: JSON in UTF-8 of one version of its format.</summary>
internal sealed record SavedBody(int FormatVersion, byte[] Json);
