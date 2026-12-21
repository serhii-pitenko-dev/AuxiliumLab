using AiSandBox.Decision.Application;
using AiSandBox.SharedKernel;
using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Decision.UnitTests;

[TestClass]
public sealed class DecisionServiceTests
{
    public required TestContext TestContext { get; init; }

    [TestMethod]
    public async Task RandomBrainGivesOneKnownActionForTheActor()
    {
        var actor = new ActorId(1);
        var session = new DecisionService().StartEpisode(new DecisionSetup(42, [new ActorSetup(actor, BrainKind.Random)]));
        var observation = new Observation(
            actor,
            new Position(0, 0),
            StepsLeftInTurn: 3,
            PreviousResult: null,
            GridWidth: 2,
            GridHeight: 1,
            VisibleCells: []);

        var decisions = await session.DecideAsync([observation], TestContext.CancellationToken);

        var decision = decisions.Single();
        Assert.AreEqual(actor, decision.ActorId);
        Assert.IsTrue(Enum.IsDefined(decision.Action));
    }
}
