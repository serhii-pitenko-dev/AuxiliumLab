namespace AiSandBox.UI.Web.Api;

/// <summary>The values of <see cref="AiSandBox.Api.Dtos.TimeLeftDto.State"/>.</summary>
internal static class TimeLeftStates
{
    /// <summary>The running stage has too few learnings or ended episodes.</summary>
    public const string NotKnown = "NotKnown";

    /// <summary>It has its episodes, but has not ended yet.</summary>
    public const string Finishing = "Finishing";

    public const string Known = "Known";
}
