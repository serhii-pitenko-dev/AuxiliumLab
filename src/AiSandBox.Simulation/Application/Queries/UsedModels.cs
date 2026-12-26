using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.Application.Queries;

internal static class UsedModels
{
    /// <param name="name">Of the training. Null when it is deleted.</param>
    /// <param name="lastName">Of a deleted one.</param>
    public static UsedModel Create(string? name, string? lastName) => new(name ?? lastName, IsDeleted: name is null);
}
