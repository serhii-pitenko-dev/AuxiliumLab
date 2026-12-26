using AiSandBox.Api.Dtos;
using AiSandBox.UI.Web.Features.Sandbox.Player;

namespace AiSandBox.UI.Web.UnitTests.Features.Sandbox.Player;

[TestClass]
public sealed class JournalTextsTests
{
    private static readonly PositionDto Exit = new(9, 5);

    [TestMethod]
    public void LinesAreThoseOfTheSpec()
    {
        Assert.AreEqual(
            "Step 12 · Turn 4 · Actor 1: right (2,3) → (3,3)",
            GetLine(new ViewedStepDto(12, 4, 1, new(2, 3), "right", "moved", [new(1, new(2, 3), new(3, 3))])));
        Assert.AreEqual(
            "Step 13 · Turn 4 · Actor 1: up, blocked at (3,3)",
            GetLine(new ViewedStepDto(13, 4, 1, new(3, 3), "up", "blocked", [])));
        Assert.AreEqual(
            "Step 14 · Turn 4 · Actor 1: stay, turn ended",
            GetLine(new ViewedStepDto(14, 4, 1, new(3, 3), "stay", "stayed", [])));
        Assert.AreEqual(
            "Step 1,234 · Turn 400 · Actor 1: right (8,5) → (9,5), exit reached",
            GetLine(new ViewedStepDto(1234, 400, 1, new(8, 5), "right", "moved", [new(1, new(8, 5), Exit)])));
    }

    [TestMethod]
    [DataRow("up-left", 1, 4)]
    [DataRow("up-right", 3, 4)]
    [DataRow("down-left", 1, 2)]
    [DataRow("down-right", 3, 2)]
    public void DiagonalStepHasItsName(string action, int x, int y)
    {
        Assert.AreEqual(
            $"Step 12 · Turn 4 · Actor 1: {action} (2,3) → ({x},{y})",
            GetLine(new ViewedStepDto(12, 4, 1, new(2, 3), action, "moved", [new(1, new(2, 3), new(x, y))])));

        // The cell where the actor is and stays, not the target.
        Assert.AreEqual(
            $"Step 13 · Turn 4 · Actor 1: {action}, blocked at (3,3)",
            GetLine(new ViewedStepDto(13, 4, 1, new(3, 3), action, "blocked", [])));
        Assert.AreEqual(
            $"Step 14 · Turn 5 · Actor 1: {action} (8,4) → (9,5), exit reached",
            GetLine(new ViewedStepDto(14, 5, 1, new(8, 4), action, "moved", [new(1, new(8, 4), Exit)])));
    }

    [TestMethod]
    public void EndSaysHowItWas()
    {
        Assert.AreEqual("Exit reached in 5 turns, 15 steps", JournalTexts.GetEnd(new(5, "ExitReached"), 15));
        Assert.AreEqual("Exit reached in 1 turn, 1 step", JournalTexts.GetEnd(new(1, "ExitReached"), 1));
        Assert.AreEqual(
            "Turn limit reached after 500 turns, 1,500 steps", JournalTexts.GetEnd(new(500, "TurnLimitReached"), 1500));
        Assert.AreEqual("Stopped after 15 steps", JournalTexts.GetEnd(new(5), 15));
        Assert.AreEqual(
            "Failed at step 7: The brain gave a decision that is not valid. (InvalidDecision)",
            JournalTexts.GetEnd(new(3, Failure: new("InvalidDecision", 7, null)), 6));
    }

    /// <summary>Spec 0014, requirement 26. The number of an enemy is its place by id, not its id.</summary>
    [TestMethod]
    public void WithEnemiesTheActorIsNamed()
    {
        var map = EpisodeMap.From(new TestEpisode(0, enemies: 2).GetMap(0));

        Assert.AreEqual(
            "Step 2 · Turn 1 · Hero: stay, turn ended",
            JournalTexts.GetLine(new ViewedStepDto(2, 1, 1, new(3, 3), "stay", "stayed", []), Exit, map));
        Assert.AreEqual(
            "Step 4 · Turn 1 · Enemy 2: right, blocked at (4,3)",
            JournalTexts.GetLine(new ViewedStepDto(4, 1, 6, new(4, 3), "right", "blocked", []), Exit, map));
    }

    [TestMethod]
    public void EndWithEnemiesSaysWhoseStepsAreMeant()
    {
        Assert.AreEqual(
            "Caught by enemy 2 after 1 turn, 1 step of the hero, 3 of all actors",
            JournalTexts.GetEnd(new(1, "Caught", CaughtBy: 2, HeroSteps: 1), 3));
        Assert.AreEqual(
            "Exit reached in 5 turns, 15 steps of the hero, 1,031 of all actors",
            JournalTexts.GetEnd(new(5, "ExitReached", HeroSteps: 15), 1031));
        Assert.AreEqual(
            "Stopped after 5 steps of the hero, 9 of all actors", JournalTexts.GetEnd(new(5, HeroSteps: 5), 9));
        Assert.AreEqual("Exit reached in 1 turn, 2 steps", JournalTexts.GetEnd(new(1, "ExitReached", HeroSteps: 2), 2));
    }

    private static string GetLine(ViewedStepDto step) => JournalTexts.GetLine(step, Exit);
}
