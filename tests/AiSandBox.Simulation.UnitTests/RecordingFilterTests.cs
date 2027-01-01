using AiSandBox.Simulation.Contracts;
using AiSandBox.Simulation.Domain;

namespace AiSandBox.Simulation.UnitTests;

/// <summary>Which episodes match the recording settings, and which settings are accepted.</summary>
[TestClass]
public sealed class RecordingFilterTests
{
    private const EpisodeOutcome Won = EpisodeOutcome.ExitReached;
    private const EpisodeOutcome Lost = EpisodeOutcome.TurnLimitReached;

    [TestMethod]
    public void WithoutConditionsEveryEpisodeMatches()
    {
        var settings = new RecordingSettings();

        Assert.AreEqual(100, settings.Maximum);
        Assert.IsTrue(Matches(settings, Won, 1, 1));
        Assert.IsTrue(Matches(settings, Lost, 100_000, null));
    }

    [TestMethod]
    [DataRow(Won, Won, true)]
    [DataRow(Won, Lost, false)]
    [DataRow(Lost, Lost, true)]
    [DataRow(Lost, Won, false)]
    public void OutcomeMustBeTheGivenOne(EpisodeOutcome given, EpisodeOutcome outcome, bool expected) =>
        Assert.AreEqual(expected, Matches(new RecordingSettings { Outcome = given }, outcome, 5, 5));

    [TestMethod]
    [DataRow(4, false)]
    [DataRow(5, true)]
    [DataRow(8, true)]
    [DataRow(9, false)]
    public void BothEndsOfTheStepsAreIncluded(int steps, bool expected) =>
        Assert.AreEqual(expected, Matches(new RecordingSettings { StepsFrom = 5, StepsTo = 8 }, Lost, steps, 2));

    [TestMethod]
    [DataRow("1.5", null, 3, 2, true, DisplayName = "3 on 2 from 1.5")]
    [DataRow(null, "1.5", 3, 2, true, DisplayName = "3 on 2 to 1.5")]
    [DataRow("1.51", null, 3, 2, false)]
    [DataRow(null, "1.49", 3, 2, false)]
    [DataRow(null, "1.33", 4, 3, false, DisplayName = "1.333... is above 1.33")]
    [DataRow("1.34", null, 4, 3, false, DisplayName = "1.333... is below 1.34")]
    [DataRow("1.33", "1.34", 4, 3, true)]
    [DataRow(null, "100000", 100_000, 1, true)]
    [DataRow("99999.99", null, 100_000, 1, true)]
    [DataRow("100000", null, 100_000, 9_999, false, DisplayName = "More than 32 bits")]
    public void PathIsComparedExactly(string? from, string? to, int steps, int shortestPath, bool expected)
    {
        var settings = new RecordingSettings { PathFrom = Parse(from), PathTo = Parse(to) };
        RecordingFilter.Check(settings);

        Assert.AreEqual(expected, Matches(settings, Won, steps, shortestPath));
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void PathMatchesOnlyWonEpisodesWithAShortestPath(bool from)
    {
        var settings = from ? new RecordingSettings { PathFrom = 1 } : new RecordingSettings { PathTo = 100_000 };

        Assert.IsTrue(Matches(settings, Won, 3, 2));
        Assert.IsFalse(Matches(settings, Lost, 3, 2));
        Assert.IsFalse(Matches(settings, Won, 3, null));
    }

    [TestMethod]
    public void AllConditionsMustBeMet()
    {
        var settings = new RecordingSettings { Outcome = Won, StepsFrom = 3, PathTo = 1.5m };

        Assert.IsTrue(Matches(settings, Won, 3, 2));
        Assert.IsFalse(Matches(settings, Won, 2, 2));
        Assert.IsFalse(Matches(settings, Won, 4, 2));
        Assert.IsFalse(Matches(settings, Lost, 3, 2));
    }

    [TestMethod]
    [DataRow("Outcome", "99")]
    [DataRow("StepsFrom", "0")]
    [DataRow("StepsTo", "100001")]
    [DataRow("PathFrom", "0.99")]
    [DataRow("PathTo", "100000.01")]
    [DataRow("PathTo", "1.001", DisplayName = "Three decimals")]
    [DataRow("Maximum", "0")]
    [DataRow("Maximum", "1001")]
    public void ValueOutsideItsLimitsIsRejected(string setting, string value) =>
        AssertRejected(With(setting, Parse(value)!.Value), setting);

    [TestMethod]
    [DataRow("StepsFrom", "1")]
    [DataRow("StepsTo", "100000")]
    [DataRow("PathFrom", "1")]
    [DataRow("PathTo", "100000")]
    [DataRow("PathTo", "1.2500", DisplayName = "Zeros at the end are no decimals")]
    [DataRow("Maximum", "1")]
    [DataRow("Maximum", "1000")]
    public void LimitIsAccepted(string setting, string value) => RecordingFilter.Check(With(setting, Parse(value)!.Value));

    [TestMethod]
    public void ContradictionIsRejected()
    {
        AssertRejected(new RecordingSettings { StepsFrom = 6, StepsTo = 5 }, "StepsFrom");
        AssertRejected(new RecordingSettings { PathFrom = 1.51m, PathTo = 1.5m }, "PathFrom");
        AssertRejected(new RecordingSettings { Outcome = Lost, PathFrom = 1 }, "Outcome");
        AssertRejected(new RecordingSettings { Outcome = Lost, PathTo = 2 }, "Outcome");
        AssertRejected(new RecordingSettings { Outcome = EpisodeOutcome.Caught, PathFrom = 1 }, "Outcome");
        AssertRejected(new RecordingSettings { Outcome = EpisodeOutcome.Caught, PathTo = 2 }, "Outcome");
        RecordingFilter.Check(new RecordingSettings { StepsFrom = 5, StepsTo = 5, PathFrom = 2, PathTo = 2, Outcome = Won });
    }

    private static bool Matches(RecordingSettings settings, EpisodeOutcome outcome, int steps, int? shortestPath) =>
        RecordingFilter.ToExpression(settings).Compile()(
            new SeriesEpisodeResult(
                1, 1, outcome, caughtBy: null, turns: 1, steps, allSteps: 1_000 + steps, blockedSteps: 0, shortestPath,
                walkedIntoEnemy: null, enemyStepsBlockedByEnemy: null));

    private static void AssertRejected(RecordingSettings settings, string setting) => Assert.AreEqual(
        setting, Assert.ThrowsExactly<InvalidEpisodeSetupException>(() => RecordingFilter.Check(settings)).Setting);

    private static decimal? Parse(string? value) =>
        value is null ? null : decimal.Parse(value, System.Globalization.CultureInfo.InvariantCulture);

    private static RecordingSettings With(string setting, decimal value) => setting switch
    {
        "Outcome" => new RecordingSettings { Outcome = (EpisodeOutcome)value },
        "StepsFrom" => new RecordingSettings { StepsFrom = (int)value },
        "StepsTo" => new RecordingSettings { StepsTo = (int)value },
        "PathFrom" => new RecordingSettings { PathFrom = value },
        "PathTo" => new RecordingSettings { PathTo = value },
        "Maximum" => new RecordingSettings { Maximum = (int)value },
        _ => throw new ArgumentOutOfRangeException(nameof(setting), setting, "Unknown setting."),
    };
}
