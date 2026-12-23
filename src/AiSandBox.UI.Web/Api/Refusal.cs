namespace AiSandBox.UI.Web.Api;

/// <summary>A request that was refused. The errors of its fields hold for the values that were sent.</summary>
/// <param name="Request">The body that was sent.</param>
/// <param name="Exception">The answer.</param>
internal sealed record Refusal(object Request, ApiException Exception)
{
    /// <summary>The error of a field, null when it has none or another value than the one that was sent.</summary>
    /// <param name="field">Its name in JSON, for example <c>recording.stepsFrom</c>.</param>
    /// <param name="getSent">Its value in the request.</param>
    /// <param name="value">What the field has now.</param>
    public string? GetError<TRequest, TValue>(string field, Func<TRequest, TValue> getSent, TValue value) =>
        Request is TRequest request && EqualityComparer<TValue>.Default.Equals(getSent(request), value)
            ? Exception.GetFieldError(field)
            : null;
}
