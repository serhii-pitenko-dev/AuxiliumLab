using AiSandBox.Api.Dtos;

namespace AiSandBox.UI.Web.Api;

/// <summary>
/// One start of a series with its request key. Sending the same object again repeats this start and never makes a second
/// series; a new start is a new object.
/// </summary>
internal sealed class SeriesStart(StartSeriesDto series)
{
    public StartSeriesDto Series { get; } = series;

    public string RequestKey { get; } = Guid.NewGuid().ToString();

    /// <summary>
    /// The first failure that left open whether the series was created. It stays until a try succeeds, because a later
    /// refusal says nothing about the earlier try.
    /// </summary>
    public ApiException? Unconfirmed { get; set; }
}
