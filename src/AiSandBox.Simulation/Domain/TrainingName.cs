using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.Domain;

/// <summary>The automatic names of trainings and experiments, made from the main settings and the id.</summary>
internal static class TrainingName
{
    public static string Create(TrainingSettings settings, IReadOnlyList<TrainingStageSettings> stages, long id) =>
        string.Join(' ', GetParts(settings, stages, [])) + GetNumber(id);

    /// <summary>
    /// Without the settings that vary. When it is too long for an experiment, the last parts before the number are left out until
    /// it fits.
    /// </summary>
    /// <param name="settings">Of any variant.</param>
    /// <param name="stages">Of all variants.</param>
    /// <param name="varying">What varies.</param>
    /// <param name="id">Of the experiment.</param>
    public static string CreateForExperiment(
        TrainingSettings settings,
        IReadOnlyList<TrainingStageSettings> stages,
        IReadOnlyCollection<VaryingSetting> varying,
        long id)
    {
        var parts = GetParts(settings, stages, varying);
        var number = GetNumber(id);
        while (string.Join(' ', parts).Length + number.Length > ExperimentLimits.MaxNameLength)
        {
            parts.RemoveAt(parts.Count - 1);
        }

        return string.Join(' ', parts) + number;
    }

    private static string GetNumber(long id) => FormattableString.Invariant($" #{id}");

    private static List<string> GetParts(
        TrainingSettings settings,
        IReadOnlyList<TrainingStageSettings> stages,
        IReadOnlyCollection<VaryingSetting> varying)
    {
        // Of the hero when both sides learn.
        var side = settings.Learns.GetSides()[0];
        var (radius, speed) = side == ActorSide.Hero
            ? (VaryingSetting.VisionRadius, VaryingSetting.ActorSpeed)
            : (VaryingSetting.EnemyVisionRadius, VaryingSetting.EnemySpeed);
        var largest = GetLargest(stages);
        var parts = new List<string> { "PPO" };
        if (settings.HasEnemies)
        {
            parts.Add(settings.Learns switch
            {
                LearningMode.Hero => "hero",
                LearningMode.Enemies => "enemies",
                _ => "both",
            });
        }

        parts.Add(FormattableString.Invariant($"{largest.Width}x{largest.Height}"));
        AddUnlessVaries(VaryingSetting.BlockSharePercent, FormattableString.Invariant($"b{settings.BlockSharePercent}"));
        AddUnlessVaries(radius, FormattableString.Invariant($"r{settings.GetVisionRadius(side)}"));
        AddUnlessVaries(speed, FormattableString.Invariant($"s{settings.GetSpeed(side)}"));
        if (settings.HasEnemies)
        {
            var typed = stages.Any(stage => stage.EnemyCount is not null) ? "m" : "";
            AddUnlessVaries(VaryingSetting.EnemyValue, $"e{settings.Enemies.Amount.ToShortText()}{typed}");
        }

        return parts;

        void AddUnlessVaries(VaryingSetting setting, string part)
        {
            if (!varying.Contains(setting))
            {
                parts.Add(part);
            }
        }
    }

    /// <summary>The largest stage: the one with the most cells, the first of several.</summary>
    private static TrainingStageSettings GetLargest(IReadOnlyList<TrainingStageSettings> stages) =>
        stages.OrderByDescending(stage => stage.Width * stage.Height).First();
}
