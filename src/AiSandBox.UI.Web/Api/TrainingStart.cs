using AiSandBox.Api.Dtos;

namespace AiSandBox.UI.Web.Api;

/// <summary>One start of a training with its request key.</summary>
internal sealed class TrainingStart(StartTrainingDto training) : RepeatableStart
{
    public StartTrainingDto Training { get; } = training;
}
