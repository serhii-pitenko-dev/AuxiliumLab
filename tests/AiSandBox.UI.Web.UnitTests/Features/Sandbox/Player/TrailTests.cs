using AiSandBox.Api.Dtos;
using AiSandBox.UI.Web.Features.Sandbox.Player;

namespace AiSandBox.UI.Web.UnitTests.Features.Sandbox.Player;

[TestClass]
public sealed class TrailTests
{
    private readonly StepWindow window = new();

    public TrailTests() => window.Replace(1,
    [
        new ViewedStepDto(1, 1, 1, new(0, 0), "right", "moved", [new(1, new(0, 0), new(1, 0))]),
        new ViewedStepDto(2, 1, 1, new(1, 0), "down", "blocked", []),
        new ViewedStepDto(3, 1, 1, new(1, 0), "up", "moved", [new(1, new(1, 0), new(1, 1))]),
        new ViewedStepDto(4, 2, 1, new(1, 1), "left", "moved", [new(1, new(1, 1), new(0, 1))]),
        new ViewedStepDto(5, 2, 1, new(0, 1), "stay", "stayed", []),
        new ViewedStepDto(6, 3, 1, new(0, 1), "left", "blocked", []),
    ]);

    [TestMethod]
    public void TurnWithAMoveABlockedMoveAndAMove()
    {
        AssertCells(Get(1), new(0, 0), new(1, 0));
        AssertCells(Get(3), new(0, 0), new(1, 0), new(1, 1));
        Assert.AreEqual(new Bump(new(1, 0), "down"), Get(3).Bumps.Single());
        Assert.IsNull(Get(3).Stay);
    }

    [TestMethod]
    public void NewTurnStartsANewTrail()
    {
        AssertCells(Get(5), new(1, 1), new(0, 1));
        Assert.IsEmpty(Get(5).Bumps);
        Assert.AreEqual(new PositionDto(0, 1), Get(5).Stay);
        AssertCells(Get(6), new PositionDto(0, 1));
        Assert.HasCount(1, Get(6).Bumps);
    }

    [TestMethod]
    public void InitialStateHasNoTrail() => Assert.AreEqual(Trail.Empty, Get(0));

    private static void AssertCells(Trail trail, params PositionDto[] cells) =>
        CollectionAssert.AreEqual(cells, trail.Cells.ToArray());

    private Trail Get(int step) => Trail.From(window.GetTurnUpTo(step));
}
