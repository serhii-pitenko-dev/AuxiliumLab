using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.Application;

/// <summary>The models that the sides of a run play with, at most one per side. Disposed together after the last episode.</summary>
internal sealed class LoadedModels : IDisposable
{
    private readonly ITrainedModel? ofHero;
    private readonly ITrainedModel? ofEnemies;

    /// <param name="loadOfHero">Null when it plays without a model.</param>
    /// <param name="loadOfEnemies">As the one of the hero.</param>
    /// <exception cref="ModelUnreadableException">One of them is missing or damaged. None stays loaded.</exception>
    public LoadedModels(Func<ITrainedModel>? loadOfHero, Func<ITrainedModel>? loadOfEnemies)
    {
        ofHero = loadOfHero?.Invoke();
        try
        {
            ofEnemies = loadOfEnemies?.Invoke();
        }
        catch
        {
            ofHero?.Dispose();
            throw;
        }
    }

    public EpisodeSetup AddTo(EpisodeSetup setup) => setup with { Model = ofHero, EnemyModel = ofEnemies };

    public void Dispose()
    {
        ofHero?.Dispose();
        ofEnemies?.Dispose();
    }
}
