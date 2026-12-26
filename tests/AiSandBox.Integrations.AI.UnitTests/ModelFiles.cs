using System.Text.Json;

namespace AiSandBox.Integrations.AI.UnitTests;

/// <summary>Models of the real trainer with examples of their numbers, made by <c>ml/make_model_examples.py</c>.</summary>
internal static class ModelFiles
{
    public static byte[] ReadOnnx(int visionRadius) => ReadOnnx($"model-r{visionRadius}");

    public static ModelExamples ReadExamples(int visionRadius) => ReadExamples($"model-r{visionRadius}");

    /// <summary>
    /// The radius is 3. Made by the same script with the trainer of spec 0015, only <c>ToyGame.new_inputs</c> was changed for
    /// it: the number of the width is 1.01 to 1.5, and of every four inputs one has exactly 1.01 and one 1.5.
    /// </summary>
    public static byte[] ReadOnnxOfWideMaps() => ReadOnnx("model-r3-wide");

    /// <inheritdoc cref="ReadOnnxOfWideMaps"/>
    public static ModelExamples ReadExamplesOfWideMaps() => ReadExamples("model-r3-wide");

    /// <summary>With version 2 of the input. The radius is 3.</summary>
    public static byte[] ReadOnnxOfVersion2() => ReadOnnx("model-v2-r3");

    private static byte[] ReadOnnx(string name) => File.ReadAllBytes(GetPath(name, "onnx"));

    private static ModelExamples ReadExamples(string name) =>
        JsonSerializer.Deserialize<ModelExamples>(File.ReadAllText(GetPath(name, "json")), JsonSerializerOptions.Web)!;

    private static string GetPath(string name, string extension) =>
        Path.Combine(AppContext.BaseDirectory, "Fixtures", $"{name}.{extension}");
}

internal sealed record ModelExamples(int VisionRadius, int InputSize, float[][] Inputs, float[][] Logits);
