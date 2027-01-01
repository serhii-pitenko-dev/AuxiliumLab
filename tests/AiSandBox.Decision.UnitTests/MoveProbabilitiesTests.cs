using AiSandBox.Decision.Application;
using AiSandBox.Decision.Contracts;
using AiSandBox.Decision.Domain;
using AiSandBox.SharedKernel;
using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Decision.UnitTests;

/// <summary>Spec 0023, AC-21 to AC-23: the probabilities that a decision of a trained model has with it.</summary>
[TestClass]
public sealed class MoveProbabilitiesTests
{
    private const long Seed = 42;
    private const int Radius = 1;
    private static readonly ActorId First = new(3);
    private static readonly ActorId Second = new(8);

    /// <summary>In percent: nine different numbers with the sum 100.</summary>
    private static readonly int[] Percents = [1, 2, 4, 7, 11, 15, 18, 20, 22];

    public required TestContext TestContext { get; init; }

    /// <summary>Every decision gets the numbers in another order.</summary>
    [TestMethod]
    public async Task DecisionHasTheNumbersFromWhichItWasDrawn()
    {
        var decided = 0;
        using var model = Load(() => GetPercents(decided++).Select(percent => MathF.Log(percent)));
        using var same = Load(() => GetPercents(decided++).Select(percent => MathF.Log(percent)));
        decided = 0;
        var with = await DecideAsync(model, withProbabilities: true);
        decided = 0;
        var without = await DecideAsync(same, withProbabilities: false);

        Assert.AreSequenceEqual(without.Select(decision => decision.Action), with.Select(decision => decision.Action));
        Assert.IsTrue(without.All(decision => decision.Probabilities is null));
        for (var index = 0; index < with.Count; index++)
        {
            Assert.AreSequenceEqual(GetPercents(index), with[index].Probabilities!.Value.ToArray(), $"Decision {index}");
        }

        static int[] GetPercents(int decision) => [.. Percents[(decision % 9)..], .. Percents[..(decision % 9)]];
    }

    [TestMethod]
    public async Task ActionIsDrawnFromTheExactNumbers()
    {
        using var model = Load(() => Enumerable.Repeat(0f, 9));
        var decisions = await DecideAsync(model, withProbabilities: true);
        var (first, second) = (new Pcg32(Seed, (ulong)First.Value), new Pcg32(Seed, (ulong)Second.Value));
        double[] exact = [.. Enumerable.Repeat(1 / 9.0, 9)];
        double[] rounded = [.. Enumerable.Repeat(0.11, 9)];

        var differs = 0;
        foreach (var decision in decisions)
        {
            var number = (decision.ActorId == First ? first : second).Next();
            Assert.AreEqual(ActionDraw.Choose(exact, number), decision.Action);
            Assert.AreEqual(new MoveProbabilities(11, 11, 11, 11, 11, 11, 11, 11, 11), decision.Probabilities);
            differs += ActionDraw.Choose(rounded, number) == decision.Action ? 0 : 1;
        }

        Assert.IsGreaterThan(0, differs);
    }

    [TestMethod]
    [DataRow(0.0, 0)]
    [DataRow(0.004, 0)]
    [DataRow(0.005, 1)]
    [DataRow(0.0149, 1)]
    [DataRow(0.125, 13)]
    [DataRow(0.995, 100)]
    [DataRow(1.0, 100)]
    public void HalfAPercentIsRoundedUp(double probability, int percent)
    {
        for (var place = 0; place < ActionDraw.ActionCount; place++)
        {
            var probabilities = new double[ActionDraw.ActionCount];
            probabilities[place] = probability;
            var expected = new int[ActionDraw.ActionCount];
            expected[place] = percent;

            Assert.AreSequenceEqual(expected, ActionDraw.ToPercents(probabilities).ToArray());
        }
    }

    [TestMethod]
    [DataRow(BrainKind.Random)]
    [DataRow(BrainKind.GoRight)]
    [DataRow(BrainKind.Chaser)]
    public async Task OtherBrainsHaveNone(BrainKind brain)
    {
        using var model = Load(() => Enumerable.Repeat(0f, 9));
        var session = new DecisionService().StartEpisode(
            new DecisionSetup(Seed, [CreateActor(First, model), new ActorSetup(Second, ActorSide.Enemy, brain)])
            {
                WithProbabilities = true,
            });

        var decisions = await session.DecideAsync([Observe(First), Observe(Second)], TestContext.CancellationToken);

        Assert.IsNotNull(decisions[0].Probabilities);
        Assert.IsNull(decisions[1].Probabilities);
    }

    /// <summary>Two actors in turn, 200 decisions each.</summary>
    private async Task<List<ActorDecision>> DecideAsync(ITrainedModel model, bool withProbabilities)
    {
        var session = new DecisionService().StartEpisode(
            new DecisionSetup(Seed, [CreateActor(First, model), CreateActor(Second, model)])
            {
                WithProbabilities = withProbabilities,
            });
        var decisions = new List<ActorDecision>();
        for (var step = 0; step < 400; step++)
        {
            decisions.AddRange(
                await session.DecideAsync([Observe(step % 2 == 0 ? First : Second)], TestContext.CancellationToken));
        }

        return decisions;
    }

    private static ActorSetup CreateActor(ActorId id, ITrainedModel model) =>
        new(id, ActorSide.Hero, BrainKind.TrainedModel) { VisionRadius = Radius, Model = model };

    private static Observation Observe(ActorId actor) => new(
        actor,
        new Position(0, 0),
        StepsLeftInTurn: 1,
        PreviousResult: null,
        GridWidth: 3,
        GridHeight: 1,
        VisibleCells: [new(new Position(0, 0), [])]);

    private static ITrainedModel Load(Func<IEnumerable<float>> getLogits) =>
        new TrainedModelLoader(new Evaluator(getLogits)).Load(new TrainedModelFile([1], Radius, InputVersion: 1));

    private sealed class Evaluator(Func<IEnumerable<float>> getLogits) : IModelEvaluatorFactory, IModelEvaluator
    {
        public int InputSize => 51;

        public IModelEvaluator Load(byte[] onnx) => this;

        public void Evaluate(ReadOnlySpan<float> input, Span<float> logits) => getLogits().ToArray().CopyTo(logits);

        public void Dispose()
        {
        }
    }
}
