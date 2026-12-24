using System.Text.Json;

namespace AiSandBox.Integrations.AI.UnitTests;

/// <summary>Models of the real trainer with examples of their numbers, made by <c>ml/make_model_examples.py</c>.</summary>
internal static class ModelFiles
{
    public static byte[] ReadOnnx(int visionRadius) => File.ReadAllBytes(GetPath(visionRadius, "onnx"));

    public static ModelExamples ReadExamples(int visionRadius) => JsonSerializer.Deserialize<ModelExamples>(
        File.ReadAllText(GetPath(visionRadius, "json")), JsonSerializerOptions.Web)!;

    private static string GetPath(int visionRadius, string extension) =>
        Path.Combine(AppContext.BaseDirectory, "Fixtures", $"model-r{visionRadius}.{extension}");
}

internal sealed record ModelExamples(int VisionRadius, int InputSize, float[][] Inputs, float[][] Logits);
