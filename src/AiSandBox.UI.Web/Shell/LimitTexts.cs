using AiSandBox.Api.Dtos;

namespace AiSandBox.UI.Web.Shell;

/// <summary>The limits of <see cref="OptionsDto"/> as the hint and the error of a field.</summary>
internal static class LimitTexts
{
    /// <summary>1 to 1,000,000</summary>
    public static string GetHint(LimitsDto limits) => $"{Format.Count(limits.Min)} to {Format.Count(limits.Max)}";

    /// <summary>Null when the value is within the limits, or empty.</summary>
    public static string? GetError(LimitsDto limits, decimal? value) =>
        value < limits.Min || value > limits.Max ? $"Must be {GetHint(limits)}." : null;

    /// <summary>Null when the value is within the limits. An empty one is an error.</summary>
    public static string? GetErrorOfRequired(LimitsDto limits, decimal? value) =>
        value is null ? $"Must be {GetHint(limits)}." : GetError(limits, value);
}
