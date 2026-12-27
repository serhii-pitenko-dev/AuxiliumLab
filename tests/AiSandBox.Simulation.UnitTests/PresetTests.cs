using AiSandBox.SharedKernel;
using AiSandBox.Simulation.Application;
using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Simulation.UnitTests;

/// <summary>The use cases of the presets. None of them needs the worker.</summary>
[TestClass]
public sealed class PresetTests
{
    [TestMethod]
    public async Task PresetsAreSavedListedByNameAndDeleted()
    {
        await using var host = new SeriesTestHost();
        var settings = new PresetSettings { Map = new MapSettings { Width = 30, Height = 20 }, ActorSpeed = 5, EnemyAmount = EnemyAmount.Fixed(0) };

        var small = await host.SavePresetAsync("small");
        var big = await host.SavePresetAsync("Big", settings);

        Assert.AreSequenceEqual(["Big", "Default", "small"], (await host.ListPresetsAsync()).Select(preset => preset.Name));
        Assert.AreEqual(new Preset(big, "Big", settings), (await host.ListPresetsAsync())[0]);
        await Assert.ThrowsExactlyAsync<PresetNameTakenException>(() => host.SavePresetAsync("BIG"));

        var defaultId = (await host.ListPresetsAsync()).Single(preset => preset.Name == "Default").Id;
        await host.DeletePresetAsync(defaultId);
        await host.DeletePresetAsync(small);
        await Assert.ThrowsExactlyAsync<PresetNotFoundException>(() => host.DeletePresetAsync(small));
        await Assert.ThrowsExactlyAsync<LastPresetException>(() => host.DeletePresetAsync(big));
        Assert.HasCount(1, await host.ListPresetsAsync());
    }

    [TestMethod]
    public async Task WithoutADatabaseNothingIsChanged()
    {
        await using var host = new SeriesTestHost();
        host.Store.Available = false;

        await Assert.ThrowsExactlyAsync<DatabaseNotReadyException>(() => host.SavePresetAsync("a"));
        await Assert.ThrowsExactlyAsync<DatabaseNotReadyException>(() => host.DeletePresetAsync(1));
        await Assert.ThrowsExactlyAsync<DatabaseNotReadyException>(host.ListPresetsAsync);

        host.Store.Available = true;
        Assert.AreEqual("Default", Assert.ContainsSingle(await host.ListPresetsAsync()).Name);
    }

    /// <summary>The second one gets its place only after the first has ended, whatever became of it.</summary>
    [TestMethod]
    public async Task LossDuringTheSaveIsUnknownAndTheNextChangeWaits()
    {
        await using var host = new SeriesTestHost();
        var held = host.Store.HoldSave(save => save.Presets > 0);
        var first = host.SavePresetAsync("a");
        await held.Reached;
        await host.Clock.UntilTimerAsync(SeriesDatabase.AnswerLimit);
        host.Clock.Advance(SeriesDatabase.AnswerLimit);
        await Assert.ThrowsExactlyAsync<DatabaseLostException>(() => first);

        var second = host.SavePresetAsync("A");
        await host.Clock.UntilTimerAsync(SeriesDatabase.AnswerLimit);
        Assert.IsFalse(second.IsCompleted);
        held.Release();

        await Assert.ThrowsExactlyAsync<PresetNameTakenException>(() => second);
        Assert.AreSequenceEqual(["a", "Default"], (await host.ListPresetsAsync()).Select(preset => preset.Name).Order());
    }
}
