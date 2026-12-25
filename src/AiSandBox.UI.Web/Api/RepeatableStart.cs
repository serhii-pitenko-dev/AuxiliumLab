namespace AiSandBox.UI.Web.Api;

/// <summary>
/// A start with a request key. Sending the same object again repeats this start and never creates a second one; a new start is
/// a new object.
/// </summary>
internal abstract class RepeatableStart
{
    public string RequestKey { get; } = Guid.NewGuid().ToString();

    /// <summary>
    /// The first failure that left open whether something was created. It stays until a try succeeds, because a later refusal
    /// says nothing about the earlier try.
    /// </summary>
    public ApiException? Unconfirmed { get; set; }
}
