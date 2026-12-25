using AiSandBox.Decision.Domain;
using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Decision.UnitTests;

/// <summary>Spec 0013, AC-16: from the numbers of a model to an action.</summary>
[TestClass]
public sealed class ActionDrawTests
{
    [TestMethod]
    public void EveryBorderDividesTwoActions()
    {
        // Sums without rounding: 1/16, 2/16, ... 8/16, 1.
        double[] probabilities = [.. Enumerable.Repeat(1 / 16.0, 8), 0.5];
        const uint share = 1u << 28;

        Assert.AreEqual(ActorAction.Up, ActionDraw.Choose(probabilities, 0));
        for (var action = 1; action <= 8; action++)
        {
            var border = (uint)action * share;
            Assert.AreEqual((ActorAction)action, ActionDraw.Choose(probabilities, border - 1), $"Below border {action}");
            Assert.AreEqual((ActorAction)(action + 1), ActionDraw.Choose(probabilities, border), $"At border {action}");
        }

        Assert.AreEqual(ActorAction.DownRight, ActionDraw.Choose(probabilities, uint.MaxValue));
    }

    [TestMethod]
    public void ActionWithoutProbabilityIsNeverDrawn()
    {
        double[] probabilities = [0, 0.5, 0, 0.5, 0, 0, 0, 0, 0];

        Assert.AreEqual(ActorAction.Down, ActionDraw.Choose(probabilities, 0));
        Assert.AreEqual(ActorAction.Right, ActionDraw.Choose(probabilities, 1u << 31));
        Assert.AreEqual(ActorAction.Right, ActionDraw.Choose(probabilities, uint.MaxValue));
    }

    [TestMethod]
    public void LastActionIsDrawnWhenRoundingLeavesNone()
    {
        double[] probabilities = [.. Enumerable.Repeat(0.111, 9)];

        Assert.AreEqual(ActorAction.DownRight, ActionDraw.Choose(probabilities, uint.MaxValue));
    }

    [TestMethod]
    [DataRow(0f)]
    [DataRow(1000f)]
    [DataRow(-1000f)]
    public void ProbabilitiesAreTheSoftmaxAlsoOfLargeNumbers(float offset)
    {
        // e^0 : e^ln(2) : e^ln(4) = 1 : 2 : 4.
        float[] logits = [offset, offset + MathF.Log(2), offset + MathF.Log(4)];
        var probabilities = new double[3];

        ActionDraw.ToProbabilities(logits, probabilities);

        Assert.AreEqual(1 / 7.0, probabilities[0], 0.0001);
        Assert.AreEqual(2 / 7.0, probabilities[1], 0.0001);
        Assert.AreEqual(4 / 7.0, probabilities[2], 0.0001);
    }
}
