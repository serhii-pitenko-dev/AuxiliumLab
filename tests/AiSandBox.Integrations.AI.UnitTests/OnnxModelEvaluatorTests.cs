using System.Text;
using AiSandBox.Integrations.AI.Models;
using AiSandBox.SharedKernel;
using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Integrations.AI.UnitTests;

/// <summary>Spec 0013, AC-16: the numbers of Host are those of the trainer.</summary>
[TestClass]
public sealed class OnnxModelEvaluatorTests
{
    private const int ActionCount = 9;

    private readonly OnnxModelEvaluatorFactory factory = new();

    public required TestContext TestContext { get; init; }

    [TestMethod]
    [DataRow("model-r5", 611)]
    [DataRow("model-r3", 251)]
    [DataRow("model-v2-r3", 349, DisplayName = "Spec 0014, AC-12: with enemies in the input")]
    public void NumbersAreThoseOfTheTrainer(string name, int inputSize)
    {
        var examples = ModelFiles.ReadExamples(name);
        using var evaluator = factory.Load(ModelFiles.ReadOnnx(name));
        Assert.AreEqual(inputSize, evaluator.InputSize);
        Assert.HasCount(256, examples.Inputs);

        var bestActions = new HashSet<int>();
        for (var index = 0; index < examples.Inputs.Length; index++)
        {
            var expected = examples.Logits[index];
            var actual = new float[ActionCount];
            evaluator.Evaluate(examples.Inputs[index], actual);

            Assert.HasCount(ActionCount, expected);
            for (var action = 0; action < ActionCount; action++)
            {
                Assert.AreEqual(expected[action], actual[action], 0.0001f, $"Example {index}, action {action}");
            }

            Assert.AreEqual(IndexOfLargest(expected), IndexOfLargest(actual), $"Example {index}");
            bestActions.Add(IndexOfLargest(actual));
        }

        Assert.IsGreaterThan(1, bestActions.Count);
    }

    /// <summary>Spec 0015, AC-13: a wider map than 100 gives a number above 1, here 1.01 to 1.5.</summary>
    [TestMethod]
    public void NumbersOfWideMapsAreThoseOfTheTrainer()
    {
        var examples = ModelFiles.ReadExamplesOfWideMaps();
        using var evaluator = factory.Load(ModelFiles.ReadOnnxOfWideMaps());
        var widths = examples.Inputs.Select(input => input[^4]).ToArray();
        Assert.HasCount(256, widths);
        Assert.IsTrue(widths.All(width => width is >= 1.01f and <= 1.5f));
        Assert.IsGreaterThanOrEqualTo(64, widths.Count(width => width == 1.01f));
        Assert.IsGreaterThanOrEqualTo(64, widths.Count(width => width == 1.5f));

        for (var index = 0; index < examples.Inputs.Length; index++)
        {
            var actual = new float[ActionCount];
            evaluator.Evaluate(examples.Inputs[index], actual);

            for (var action = 0; action < ActionCount; action++)
            {
                Assert.AreEqual(examples.Logits[index][action], actual[action], 0.0001f, $"Example {index}, action {action}");
            }

            Assert.AreEqual(IndexOfLargest(examples.Logits[index]), IndexOfLargest(actual), $"Example {index}");
        }
    }

    [TestMethod]
    public void ManyThreadsGetTheSameNumbersAsOne()
    {
        var inputs = ModelFiles.ReadExamples(5).Inputs;
        using var evaluator = factory.Load(ModelFiles.ReadOnnx(5));
        var expected = inputs.Select(Evaluate).ToArray();

        Parallel.For(
            0,
            20 * inputs.Length,
            new ParallelOptions { MaxDegreeOfParallelism = 8, CancellationToken = TestContext.CancellationToken },
            index => Assert.AreSequenceEqual(expected[index % inputs.Length], Evaluate(inputs[index % inputs.Length])));

        float[] Evaluate(float[] input)
        {
            var logits = new float[ActionCount];
            evaluator.Evaluate(input, logits);
            return logits;
        }
    }

    [TestMethod]
    [DataRow(250, 9)]
    [DataRow(252, 9)]
    [DataRow(251, 8)]
    [DataRow(251, 10)]
    public void OtherSizesAreRejected(int inputSize, int outputSize)
    {
        using var evaluator = factory.Load(ModelFiles.ReadOnnx(3));

        Assert.ThrowsExactly<ArgumentException>(() => evaluator.Evaluate(new float[inputSize], new float[outputSize]));
    }

    [TestMethod]
    public void FileThatIsNoModelIsUnreadable()
    {
        var onnx = ModelFiles.ReadOnnx(3);

        AssertUnreadable([]);
        AssertUnreadable([1, 2, 3]);
        AssertUnreadable(onnx[..(onnx.Length / 2)]);
    }

    [TestMethod]
    [DataRow("input", "inputs")]
    [DataRow("logits", "values")]
    public void ModelWithOtherNamesIsUnreadable(string name, string otherName)
    {
        // The same length: the file has the length of every text.
        var text = Encoding.Latin1.GetString(ModelFiles.ReadOnnx(3));
        Assert.Contains(name, text);

        AssertUnreadable(Encoding.Latin1.GetBytes(text.Replace(name, otherName[..name.Length].ToUpperInvariant())));
    }

    private void AssertUnreadable(byte[] onnx)
    {
        var exception = Assert.ThrowsExactly<ModelUnreadableException>(() => factory.Load(onnx).Dispose());

        Assert.AreEqual(ErrorCodes.ModelUnreadable, exception.Code);
    }

    private static int IndexOfLargest(float[] numbers) => Array.IndexOf(numbers, numbers.Max());
}
