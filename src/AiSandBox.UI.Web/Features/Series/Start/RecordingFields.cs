using AiSandBox.Api.Dtos;
using AiSandBox.UI.Web.Api;
using AiSandBox.UI.Web.Shell;

namespace AiSandBox.UI.Web.Features.Series.Start;

/// <summary>The recording of a batch as its fields have it. An empty field is no condition.</summary>
public sealed class RecordingFields
{
    private readonly RecordingOptionsDto options;

    internal RecordingFields(RecordingOptionsDto options)
    {
        this.options = options;
        Maximum = options.Maximum.Default;
    }

    /// <summary>Off: nothing is recorded.</summary>
    public bool IsOn { get; set; }

    /// <summary>Null: any.</summary>
    public string? Outcome { get; set; }

    public int? StepsFrom { get; set; }

    public int? StepsTo { get; set; }

    public decimal? PathFrom { get; set; }

    public decimal? PathTo { get; set; }

    public int? Maximum { get; set; }

    /// <summary>The steps of actors with a trained model have the probabilities of their moves.</summary>
    public bool WithProbabilities { get; set; }

    /// <summary>Only an episode that reached the exit has a path to compare. Otherwise its fields are not sent.</summary>
    internal bool HasPath => Outcome is null or EpisodeOutcomes.ExitReached;

    internal string PathHint =>
        $"{LimitTexts.GetHint(options.Path)}, at most {options.PathDecimals} decimals";

    /// <summary>Why the fields of the path are locked, null when they are not.</summary>
    internal string? PathReason => HasPath ? null : "Only when the exit is reached";

    /// <summary>With what a series has. Null: it does not record.</summary>
    internal void FillWith(RecordingSettingsDto? recording)
    {
        IsOn = recording is not null;
        Outcome = recording?.Outcome;
        (StepsFrom, StepsTo) = (recording?.StepsFrom, recording?.StepsTo);
        (PathFrom, PathTo) = (recording?.PathFrom, recording?.PathTo);
        Maximum = recording?.Maximum ?? options.Maximum.Default;
        WithProbabilities = recording?.WithProbabilities ?? false;
    }

    /// <summary>Null when nothing is recorded.</summary>
    internal RecordingSettingsDto? ToDto() => !IsOn ? null : new RecordingSettingsDto
    {
        Outcome = Outcome,
        StepsFrom = StepsFrom,
        StepsTo = StepsTo,
        PathFrom = HasPath ? PathFrom : null,
        PathTo = HasPath ? PathTo : null,
        Maximum = Maximum ?? options.Maximum.Default,
        WithProbabilities = WithProbabilities,
    };

    /// <summary>For a value within its limits.</summary>
    internal string? GetStepsFromError(int? value) => GetOrderError(value, StepsTo);

    internal string? GetPathFromError(decimal? value) =>
        !HasPath ? null : GetPathError(value) ?? GetOrderError(value, PathTo);

    internal string? GetPathToError(decimal? value) => !HasPath ? null : GetPathError(value);

    private string? GetPathError(decimal? value) =>
        LimitTexts.GetError(options.Path, value) ?? LimitTexts.GetErrorOfDecimals(options.PathDecimals, value);

    private static string? GetOrderError(decimal? from, decimal? to) =>
        from > to ? "Must not be greater than the other end." : null;
}
