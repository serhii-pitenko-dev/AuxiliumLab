using AiSandBox.Simulation.Contracts;
using AiSandBox.Simulation.Domain;

namespace AiSandBox.Simulation.Application;

/// <summary>The trainings whose models something added in this unit will use.</summary>
/// <param name="OfHero">Null when it plays without a model, and when there is no such training.</param>
/// <param name="OfEnemies">As the one of the hero.</param>
internal sealed record ModelsToUse(Training? OfHero, Training? OfEnemies)
{
    /// <summary>Locks them in the order of their ids, so that two units never wait for each other.</summary>
    public static async Task<ModelsToUse> FindAsync(
        ISeriesUnitOfWork unitOfWork, long? idOfHero, long? idOfEnemies, CancellationToken cancellationToken)
    {
        var found = new Dictionary<long, Training?>();
        foreach (var id in new[] { idOfHero, idOfEnemies }.OfType<long>().Distinct().Order())
        {
            found[id] = await unitOfWork.FindModelToUseAsync(id, cancellationToken);
        }

        return new ModelsToUse(Get(idOfHero), Get(idOfEnemies));

        Training? Get(long? id) => id is { } given ? found[given] : null;
    }

    /// <summary>The vision radius of the hero.</summary>
    /// <param name="modelId">Null when it plays without a model.</param>
    /// <param name="given">The one of the settings.</param>
    /// <param name="useThatOfModel">Nobody has asked for the one of the settings.</param>
    /// <exception cref="InvalidEpisodeSetupException">The model cannot be chosen, or it has another radius.</exception>
    public int GetRadiusOfHero(long? modelId, int given, bool useThatOfModel) =>
        GetRadius(ActorSide.Hero, OfHero, modelId, given, useThatOfModel);

    /// <summary>As <see cref="GetRadiusOfHero"/>.</summary>
    public int GetRadiusOfEnemies(long? modelId, int given, bool useThatOfModel) =>
        GetRadius(ActorSide.Enemy, OfEnemies, modelId, given, useThatOfModel);

    /// <summary>The settings of the enemies with the radius that they play with.</summary>
    /// <exception cref="InvalidEpisodeSetupException">The model cannot be chosen, or it has another radius.</exception>
    public EnemySettings AddRadiusTo(EnemySettings enemies, bool useThatOfModel) => enemies with
    {
        VisionRadius = GetRadiusOfEnemies(enemies.ModelId, enemies.VisionRadius, useThatOfModel),
    };

    private static int GetRadius(ActorSide side, Training? training, long? modelId, int given, bool useThatOfModel) =>
        modelId is { } id
            ? ModelChoice.GetVisionRadius(side, id, training?.GetModelRadius(side), useThatOfModel ? null : given)
            : given;
}
