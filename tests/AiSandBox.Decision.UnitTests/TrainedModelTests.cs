using AiSandBox.Decision.Application;
using AiSandBox.Decision.Contracts;
using AiSandBox.SharedKernel;
using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Decision.UnitTests;

/// <summary>The loader and the brain with a model made by hand.</summary>
[TestClass]
public sealed class TrainedModelTests
{
    private const long Seed = 42;
    private const int Radius = 1;
    private const int InputSize = 51;
    private static readonly ActorId First = new(1);
    private static readonly ActorId Second = new(2);

    public required TestContext TestContext { get; init; }

    [TestMethod]
    public async Task EveryDecisionUsesOneNumberOfTheActorsOwnSequence()
    {
        // Every action has the same probability.
        using var model = Load(new FakeEvaluator());
        var session = new DecisionService().StartEpisode(CreateSetup(model, First, Second));
        var (first, second) = (new Pcg32(Seed, 1), new Pcg32(Seed, 2));

        for (var step = 0; step < 200; step++)
        {
            var decisions = await session.DecideAsync([Observe(Second), Observe(First)], TestContext.CancellationToken);

            Assert.AreSequenceEqual([new(Second, Choose(second.Next())), new(First, Choose(first.Next()))], decisions);
        }

        static ActorAction Choose(uint number) => (ActorAction)(1 + (int)(number / 4294967296.0 * 9));
    }

    [TestMethod]
    public async Task MemoryOfAnActorIsNotInTheInputOfAnother()
    {
        var evaluator = new FakeEvaluator();
        using var model = Load(evaluator);
        var session = new DecisionService().StartEpisode(CreateSetup(model, First, Second));

        await session.DecideAsync([Observe(First, x: 0)], TestContext.CancellationToken);
        await session.DecideAsync([Observe(First, x: 1), Observe(Second, x: 1)], TestContext.CancellationToken);

        // The cell on the left of the actor, in the group "visited".
        const int visitedOnTheLeft = (4 * 9) + 3;
        Assert.AreSequenceEqual([0, 1, 0], evaluator.Inputs.TakeLast(3).Select(input => input[visitedOnTheLeft]));
    }

    [TestMethod]
    [DataRow(float.NaN)]
    [DataRow(float.PositiveInfinity)]
    [DataRow(float.NegativeInfinity)]
    public async Task NumberThatIsNotFiniteIsAnErrorAndNoAction(float number)
    {
        var evaluator = new FakeEvaluator();
        using var model = Load(evaluator);
        var session = new DecisionService().StartEpisode(CreateSetup(model, First));
        evaluator.LastLogit = number;

        await Assert.ThrowsExactlyAsync<InvalidDecisionException>(
            async () => await session.DecideAsync([Observe(First)], TestContext.CancellationToken));
    }

    [TestMethod]
    [DataRow(InputSize + 1, 1, 0f)]
    [DataRow(InputSize, 2, 0f)]
    [DataRow(InputSize, 0, 0f)]
    [DataRow(InputSize, 1, float.NaN)]
    public void ModelThatDoesNotFitIsNotLoaded(int inputSize, int inputVersion, float logit)
    {
        var evaluator = new FakeEvaluator { InputSize = inputSize, LastLogit = logit };

        var exception = Assert.ThrowsExactly<ModelUnreadableException>(() => Load(evaluator, inputVersion).Dispose());

        Assert.AreEqual(ErrorCodes.ModelUnreadable, exception.Code);
        Assert.AreEqual(evaluator.IsLoaded, evaluator.IsDisposed);
    }

    [TestMethod]
    public void DisposingTheModelDisposesTheEvaluator()
    {
        var evaluator = new FakeEvaluator();

        var model = Load(evaluator);
        Assert.IsFalse(evaluator.IsDisposed);
        model.Dispose();

        Assert.IsTrue(evaluator.IsDisposed);
    }

    [TestMethod]
    public void BrainWithoutAModelIsRejected() => Assert.ThrowsExactly<ArgumentException>(
        () => new DecisionService().StartEpisode(CreateSetup(model: null, First)));

    private static ITrainedModel Load(FakeEvaluator evaluator, int inputVersion = 1) =>
        new TrainedModelLoader(evaluator).Load(new TrainedModelFile([1], Radius, inputVersion));

    private static DecisionSetup CreateSetup(ITrainedModel? model, params ActorId[] actors) =>
        new(Seed,
        [
            .. actors.Select(actor => new ActorSetup(actor, ActorSide.Hero, BrainKind.TrainedModel)
            {
                VisionRadius = Radius,
                Model = model,
            }),
        ]);

    private static Observation Observe(ActorId actor, int x = 0) => new(
        actor, new Position(x, 0), StepsLeftInTurn: 1, PreviousResult: null, GridWidth: 3, GridHeight: 1, VisibleCells: []);

    /// <summary>Gives zeros, except for the last action, and keeps the inputs.</summary>
    private sealed class FakeEvaluator : IModelEvaluatorFactory, IModelEvaluator
    {
        public List<float[]> Inputs { get; } = [];

        public int InputSize { get; init; } = TrainedModelTests.InputSize;

        public float LastLogit { get; set; }

        public bool IsLoaded { get; private set; }

        public bool IsDisposed { get; private set; }

        public IModelEvaluator Load(byte[] onnx)
        {
            IsLoaded = true;
            return this;
        }

        public void Evaluate(ReadOnlySpan<float> input, Span<float> logits)
        {
            Inputs.Add(input.ToArray());
            logits.Clear();
            logits[^1] = LastLogit;
        }

        public void Dispose() => IsDisposed = true;
    }
}
