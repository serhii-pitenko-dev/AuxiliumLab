using AiSandBox.SharedKernel;
using AiSandBox.Simulation.Contracts;
using AiSandBox.Simulation.Domain;

namespace AiSandBox.Simulation.UnitTests;

/// <summary>The rules for the name, the settings and the number of the presets.</summary>
[TestClass]
public sealed class PresetListTests
{
    private static readonly PresetSettings Settings = new() { Map = new MapSettings { Width = 30 }, MaxTurns = 7, EnemyAmount = EnemyAmount.Fixed(0) };

    [TestMethod]
    [DataRow("a")]
    [DataRow("Big map, 30 x 30")]
    [DataRow("12345678901234567890123456789012345678901234567890", DisplayName = "50 characters")]
    public void PresetHasItsNameAndSettings(string name)
    {
        var added = List(1).Add(name, Settings);

        Assert.AreEqual((name, Settings), (added.Name, added.Settings));
        Assert.HasCount(name.Length, added.NormalizedName);
    }

    [TestMethod]
    [DataRow("")]
    [DataRow(" ")]
    [DataRow(" a")]
    [DataRow("a\t")]
    [DataRow("a\0b")]
    [DataRow("123456789012345678901234567890123456789012345678901", DisplayName = "51 characters")]
    public void WrongNameIsRefused(string name) => Assert.AreEqual(
        nameof(Preset.Name),
        Assert.ThrowsExactly<InvalidEpisodeSetupException>(() => List(1).Add(name, Settings)).Setting);

    [TestMethod]
    public void SettingOutsideItsLimitsIsRefused()
    {
        (string Setting, PresetSettings Settings)[] wrong =
        [
            (nameof(MapSettings.Width), new() { Map = new MapSettings { Width = 1 } }),
            (nameof(MapSettings.Height), new() { Map = new MapSettings { Height = 101 } }),
            (nameof(MapSettings.BlockSharePercent), new() { Map = new MapSettings { BlockSharePercent = 51 } }),
            (nameof(PresetSettings.MaxTurns), new() { MaxTurns = 0 }),
            (nameof(PresetSettings.ActorSpeed), new() { ActorSpeed = 11 }),
            (nameof(PresetSettings.VisionRadius), new() { VisionRadius = -2 }),
            (nameof(PresetSettings.VisionRadius), new() { VisionRadius = 101 }),
            (nameof(PresetSettings.ActorBrain), new() { ActorBrain = (BrainKind)99 }),
        ];
        foreach (var (setting, settings) in wrong)
        {
            var exception = Assert.ThrowsExactly<InvalidEpisodeSetupException>(() => List(1).Add("a", settings));
            Assert.AreEqual(setting, exception.Setting);
        }
    }

    [TestMethod]
    public void SettingsOfEnemiesAreKeptOnlyWithEnemies()
    {
        var enemies = new EnemySettings { Speed = 4, VisionRadius = 9, Brain = BrainKind.Random };
        var settings = new PresetSettings { Map = new MapSettings { EnemyCount = 1, EnemyDistance = 7 }, Enemies = enemies };
        var kept = settings with { EnemyAmount = EnemyAmount.Fixed(1) };

        Assert.AreEqual(kept, List(1).Add("a", settings).Settings);
        Assert.AreEqual(
            new PresetSettings { EnemyAmount = EnemyAmount.Fixed(0) },
            List(1).Add("a", settings with { Map = settings.Map with { EnemyCount = 0 } }).Settings);
    }

    [TestMethod]
    [DataRow("Preset 1")]
    [DataRow("pReSeT 1")]
    public void NameIsUniqueWithoutCase(string name)
    {
        var presets = List(2);

        Assert.AreEqual(
            ErrorCodes.PresetNameTaken,
            Assert.ThrowsExactly<PresetNameTakenException>(() => presets.Add(name, Settings)).Code);

        presets.Remove(1);
        Assert.AreEqual(name, presets.Add(name, Settings).Name);
    }

    [TestMethod]
    public void ThereAreAtMostOneHundred()
    {
        var presets = List(99);
        presets.Add("the last place", Settings);

        Assert.AreEqual(
            ErrorCodes.PresetLimitReached,
            Assert.ThrowsExactly<PresetLimitException>(() => presets.Add("one more", Settings)).Code);

        presets.Remove(5);
        presets.Add("one more", Settings);
    }

    [TestMethod]
    public void LastOneCannotBeRemoved()
    {
        var presets = List(2);
        Assert.AreEqual("Preset 2", presets.Remove(2).Name);

        Assert.AreEqual(
            ErrorCodes.PresetNotFound, Assert.ThrowsExactly<PresetNotFoundException>(() => presets.Remove(2)).Code);
        Assert.AreEqual(ErrorCodes.LastPreset, Assert.ThrowsExactly<LastPresetException>(() => presets.Remove(1)).Code);
    }

    /// <summary>Presets with the ids and names 1, 2, 3...</summary>
    private static PresetList List(int count) => new(Enumerable.Range(1, count).Select(id =>
    {
        var preset = new SavedPreset($"Preset {id}", new PresetSettings());
        typeof(SavedPreset).GetProperty(nameof(SavedPreset.Id))!.SetValue(preset, id);
        return preset;
    }));
}
