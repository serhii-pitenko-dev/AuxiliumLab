using AiSandBox.Api.Dtos;

namespace AiSandBox.UI.Web.Api;

/// <summary>One start of a series with its request key.</summary>
internal sealed class SeriesStart(StartSeriesDto series) : RepeatableStart
{
    public StartSeriesDto Series { get; } = series;
}
