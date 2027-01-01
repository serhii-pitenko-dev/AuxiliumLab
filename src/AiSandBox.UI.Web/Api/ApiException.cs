using AiSandBox.Api.Dtos;
using AiSandBox.SharedKernel;

namespace AiSandBox.UI.Web.Api;

/// <summary>
/// The only exception of <see cref="IApiClient"/>: a request was refused or got no answer. What it means is in
/// <see cref="Code"/>; <see cref="Exception.Message"/> is never shown.
/// </summary>
internal sealed class ApiException(
    string code,
    int? status = null,
    string? traceId = null,
    IReadOnlyDictionary<string, IReadOnlyList<string>>? fieldErrors = null,
    Exception? innerException = null)
    : Exception($"The request failed with code {code}.", innerException)
{
    /// <summary>
    /// The only code that does not come from Host: the server was not reached, the connection was lost, or there was no
    /// answer in time.
    /// </summary>
    public const string NoAnswer = "NoAnswer";

    private const int ServiceUnavailable = 503;

    /// <summary>One of <see cref="ErrorCodes"/>, <see cref="NoAnswer"/> or one that this UI does not know.</summary>
    public string Code { get; } = code;

    /// <summary>Null when there was no answer.</summary>
    public int? Status { get; } = status;

    /// <summary>As the log of Host writes it, 32 characters.</summary>
    public string? TraceId { get; } = traceId;

    /// <summary>The errors by the name of the field in JSON, for example <c>recording.stepsFrom</c>.</summary>
    public IReadOnlyDictionary<string, IReadOnlyList<string>> FieldErrors { get; } =
        fieldErrors ?? new Dictionary<string, IReadOnlyList<string>>();

    /// <summary>Only of <see cref="ErrorCodes.ModelInUse"/>: the series that use the model and have not ended.</summary>
    public IReadOnlyList<long> SeriesIds { get; init; } = [];

    /// <summary>Only of <see cref="ErrorCodes.ModelInUse"/>: the presets that use the model.</summary>
    public IReadOnlyList<string> PresetNames { get; init; } = [];

    /// <summary>
    /// Only of <see cref="ErrorCodes.ModelInUse"/>: the queued and running trainings in which the opponent plays with the model.
    /// </summary>
    public IReadOnlyList<string> TrainingNames { get; init; } = [];

    /// <summary>
    /// Only of <see cref="ErrorCodes.ExperimentInUse"/>: every variant whose model is used, with everything that uses it. Of
    /// <see cref="ErrorCodes.ExperimentPartlyDeleted"/>: the same of the one that is left.
    /// </summary>
    public IReadOnlyList<VariantInUseDto> Variants { get; init; } = [];

    /// <summary>Only of <see cref="ErrorCodes.ExperimentNameTaken"/>.</summary>
    public TakenExperimentName? TakenExperimentName { get; init; }

    /// <summary>
    /// The server or its database cannot be used now. The same request can succeed later. Not when only the trainer is off:
    /// then Host has refused the start, and trying again does not help until the user has started the trainer.
    /// </summary>
    public bool IsUnavailable =>
        Code == NoAnswer || (Status == ServiceUnavailable && Code != ErrorCodes.TrainerNotAvailable);

    /// <summary>Whether a command with this end was carried out is unknown.</summary>
    public bool IsUnconfirmed => Code is NoAnswer or ErrorCodes.DatabaseLost;

    /// <summary>The errors of one field in one text, null when it has none.</summary>
    public string? GetFieldError(string field) =>
        FieldErrors.TryGetValue(field, out var errors) ? string.Join(' ', errors) : null;
}
