using AiSandBox.Api.Dtos;
using AiSandBox.UI.Web.Features.Statistics.Charts.Runs;

namespace AiSandBox.UI.Web.UnitTests.Features.Statistics.Charts;

/// <summary>The table of requirement 21.</summary>
[TestClass]
public sealed class RunDifferencesTests
{
    private static readonly SeriesDto One =
        ChartData.Series(1) with { Enemies = TestData.NoEnemies with { Count = 2 } };

    private static readonly SeriesDto Ready =
        One with { BlockSharePercent = null, MapSource = new MapSourceDto(MapSourceDto.Json) };

    public static IEnumerable<(string Text, SeriesDto Other, RunAxis[] Axes)> Settings =>
    [
        ("The speeds of the hero are different.", One with { ActorSpeed = 9 }, []),
        ("The vision radii of the hero are different.", One with { VisionRadius = 9 }, [RunAxis.VisionRadius]),
        ("The shares of blocks are different.", One with { BlockSharePercent = 9 }, [RunAxis.BlockShare]),
        ("The map sizes are different.", One with { Width = 9 }, [RunAxis.MapSize]),
        ("The numbers of episodes are different.", One with { Episodes = 9 }, []),
        ("The maximum turns are different.", One with { MaxTurns = 9 }, [RunAxis.MapSize]),
        (
            "The settings of the enemies are different.",
            One with { Enemies = One.Enemies with { Count = 9 } },
            [RunAxis.EnemySetting, RunAxis.EnemyCount]),
        ("The speeds of the enemies are different.", One with { Enemies = One.Enemies with { Speed = 9 } }, []),
        ("The vision radii of the enemies are different.", One with { Enemies = One.Enemies with { VisionRadius = 9 } }, []),
        (
            "The smallest distances of the enemies are different.",
            One with { Enemies = One.Enemies with { Distance = 9 } },
            []),
    ];

    [TestMethod]
    [DynamicData(nameof(Settings))]
    public void DifferentSettingIsAWarningUnlessItIsOnTheAxis(string text, SeriesDto other, RunAxis[] axes)
    {
        foreach (var chosen in RunAxis.All)
        {
            var found = Find(chosen, [], One, other with { Id = 2 });

            Assert.AreSequenceEqual(axes.Contains(chosen) ? [] : [text], found.Warnings, chosen.Name);
            Assert.IsEmpty(found.Remarks);
        }
    }

    [TestMethod]
    public void WhatDoesNotMatterIsNotNamed()
    {
        var found = Find(
            RunAxis.MapSize,
            [],
            One,
            One with { Id = 2, Brain = "GoRight", Threads = 3, Recording = null, Enemies = One.Enemies with { Brain = "Random" } });

        Assert.IsEmpty(found.Warnings);
        Assert.IsEmpty(found.Remarks);
    }

    /// <summary>Its other settings of the enemies are only defaults.</summary>
    [TestMethod]
    public void SeriesWithoutEnemiesDiffersOnlyInTheirNumber()
    {
        var without = One with { Id = 2, Enemies = TestData.NoEnemies with { Speed = 9, VisionRadius = 9, Distance = 9 } };

        Assert.AreSequenceEqual(["The settings of the enemies are different."], Find(RunAxis.MapSize, [], One, without).Warnings);
    }

    /// <summary>Spec 0021, requirement 27.</summary>
    [TestMethod]
    public void EnemiesDifferInTheirSettingAndNotInTheirNumber()
    {
        var small = Set(1, "Per10x10BySide", 3, 6);
        var large = Set(2, "Per10x10BySide", 3.00m, 9) with { Width = 30, Height = 30 };
        var other = Set(3, "FixedNumber", null, 6);
        Assert.AreSequenceEqual(["The map sizes are different."], Find(RunAxis.VisionRadius, [], small, large).Warnings);
        Assert.IsEmpty(Find(RunAxis.MapSize, [], small, large).Warnings);
        Assert.AreSequenceEqual(["The settings of the enemies are different."], Find(RunAxis.MapSize, [], small, other).Warnings);
        Assert.IsEmpty(Find(RunAxis.EnemyCount, [], small, other).Warnings);
        Assert.IsEmpty(Find(RunAxis.EnemySetting, [], small, other).Warnings);

        // A ready map has only its number.
        var ready = Set(4, null, null, 6) with { BlockSharePercent = null, MapSource = new(MapSourceDto.Json), Width = 9 };
        Assert.IsEmpty(Find(RunAxis.MapSize, [], small, ready).Warnings);
        Assert.AreSequenceEqual(
            ["The numbers of enemies are different."],
            Find(RunAxis.MapSize, [], small, ready with { Enemies = ready.Enemies with { Count = 7 } }).Warnings);

        // In every way there are none.
        Assert.IsEmpty(Find(RunAxis.MapSize, [], Set(5, "PercentOfCells", 0, 0), Set(6, "FixedNumber", null, 0)).Warnings);

        static SeriesDto Set(long id, string? way, decimal? value, int count) =>
            One with { Id = id, Enemies = One.Enemies with { Way = way, Value = value, Count = count } };
    }

    [TestMethod]
    public void SeedsAreANeutralRemark()
    {
        var found = Find(RunAxis.MapSize, [], One, One with { Id = 2, Seed = 9 }, Ready with { Id = 3, Width = 9, Seed = 5 });

        Assert.IsEmpty(found.Warnings);
        Assert.AreSequenceEqual(["The seeds of the generated maps are different."], found.Remarks);
    }

    [TestMethod]
    public void MapsAreComparedWithinAGroupOnlyWhenTheirSizeIsOnTheAxis()
    {
        IReadOnlyList<IReadOnlyList<long>> maps = [[1, 2], [3]];
        SeriesDto[] ready = [Ready, Ready with { Id = 2, MapSource = new(MapSourceDto.Recording, 5, 6, 7) }, Ready with { Id = 3 }];
        Assert.IsEmpty(Find(RunAxis.VisionRadius, maps, ready[0], ready[1]).Warnings);
        Assert.AreSequenceEqual(["The ready maps are different."], Find(RunAxis.VisionRadius, maps, ready).Warnings);
        Assert.AreSequenceEqual(["The ready maps are different within a map size."], Find(RunAxis.MapSize, maps, ready).Warnings);
        Assert.IsEmpty(Find(RunAxis.MapSize, maps, ready[0], ready[2] with { Width = 9 }).Warnings);
        Assert.AreSequenceEqual(
            ["Generated and ready maps are together."],
            Find(RunAxis.VisionRadius, maps, ready[0], One with { Id = 4 }).Warnings);
        Assert.IsEmpty(Find(RunAxis.MapSize, maps, ready[0], One with { Id = 4, Width = 9 }).Warnings);
        Assert.AreSequenceEqual(
            ["Generated and ready maps are together, and there are different ready maps."],
            Find(RunAxis.VisionRadius, maps, [.. ready, One with { Id = 4 }]).Warnings);
    }

    [TestMethod]
    public void EveryDifferenceIsNamedAndThoseOnTheAxisAreNot()
    {
        var other = One with
        {
            Id = 2, ActorSpeed = 9, VisionRadius = 9, BlockSharePercent = 9, Width = 9, Episodes = 9, MaxTurns = 9, Seed = 9,
            Enemies = One.Enemies with { Count = 9, Speed = 9, VisionRadius = 9, Distance = 9 },
        };

        foreach (var axis in RunAxis.All)
        {
            var found = Find(axis, [], One, other);

            Assert.AreSequenceEqual(
                Settings.Where(setting => !setting.Axes.Contains(axis)).Select(setting => setting.Text).Order(),
                found.Warnings.Order(),
                axis.Name);
            Assert.AreSequenceEqual(["The seeds of the generated maps are different."], found.Remarks);
        }
    }

    /// <summary>Equal ready maps can come from different places, and their seeds make no maps.</summary>
    [TestMethod]
    public void EqualReadyMapsAreNotNamed()
    {
        SeriesDto[] equal =
        [
            Ready with { Seed = 1 },
            Ready with { Id = 2, Seed = 2, MapSource = new(MapSourceDto.Recording, 5, 6, 7) },
            Ready with { Id = 3, Seed = 3, MapSource = new(MapSourceDto.Recording, 8, 9, 0) },
        ];

        foreach (var axis in RunAxis.All)
        {
            var found = Find(axis, [[3, 2, 1]], equal);
            Assert.IsEmpty(found.Warnings, axis.Name);
            Assert.IsEmpty(found.Remarks, axis.Name);

            // One that cannot be read is alone in its group.
            Assert.AreSequenceEqual(
                [axis == RunAxis.MapSize ? "The ready maps are different within a map size." : "The ready maps are different."],
                Find(axis, [[1, 2], [3]], equal).Warnings,
                axis.Name);
        }
    }

    /// <summary>A generated map in a group with two equal ready ones, and one with different ones in it.</summary>
    [TestMethod]
    public void MixedMapsAreOneSentenceWithinAMapSize()
    {
        SeriesDto[] series = [Ready, Ready with { Id = 2 }, One with { Id = 3 }, Ready with { Id = 4, Width = 9 }];

        Assert.AreSequenceEqual(
            ["Generated and ready maps are together within a map size."], Find(RunAxis.MapSize, [[1, 2], [4]], series).Warnings);
        Assert.AreSequenceEqual(
            ["Generated and ready maps are together within a map size, and there are different ready maps."],
            Find(RunAxis.MapSize, [[1], [2], [4]], series).Warnings);
    }

    [TestMethod]
    public void SettingsOfEnemiesThatAreNotThereAreNotNamed()
    {
        var without = One with { Enemies = TestData.NoEnemies };

        var found = Find(
            RunAxis.MapSize,
            [],
            without,
            without with { Id = 2, Enemies = TestData.NoEnemies with { Speed = 9, VisionRadius = 9, Distance = 9, Brain = "Random" } });

        Assert.IsEmpty(found.Warnings);
    }

    private static RunDifferences Find(RunAxis axis, IReadOnlyList<IReadOnlyList<long>> maps, params SeriesDto[] series) =>
        RunDifferences.Find(series, axis, maps);
}
