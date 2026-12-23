namespace AiSandBox.Api.Dtos;

/// <summary>The limits and defaults of <see cref="RecordingSettingsDto"/>.</summary>
public sealed record RecordingOptionsDto
{
    public required IReadOnlyList<string> Outcomes { get; init; }

    /// <summary>Of <see cref="RecordingSettingsDto.StepsFrom"/> and <see cref="RecordingSettingsDto.StepsTo"/>.</summary>
    public required LimitsDto Steps { get; init; }

    /// <summary>Of <see cref="RecordingSettingsDto.PathFrom"/> and <see cref="RecordingSettingsDto.PathTo"/>.</summary>
    public required LimitsDto Path { get; init; }

    /// <summary>The most decimals of a path limit.</summary>
    public required int PathDecimals { get; init; }

    public required LimitsDto Maximum { get; init; }
}
