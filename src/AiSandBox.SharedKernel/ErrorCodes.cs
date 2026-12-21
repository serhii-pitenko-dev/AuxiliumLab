namespace AiSandBox.SharedKernel;

public static class ErrorCodes
{
    /// <summary>Any failure that is not an <see cref="AppException"/>.</summary>
    public const string Unexpected = "Unexpected";

    /// <summary>A setting of an episode, or its ready initial state, is not valid.</summary>
    public const string InvalidEpisodeSetup = "InvalidEpisodeSetup";

    /// <summary>The decisions of a step are not exactly one known action for each actor that was asked.</summary>
    public const string InvalidDecision = "InvalidDecision";
}
