using AiSandBox.Api.Dtos;
using AiSandBox.UI.Web.Shell;

namespace AiSandBox.UI.Web.Features.Training.Start;

/// <summary>What a reward or penalty can be.</summary>
public sealed record RewardLimits(DecimalLimitsDto Limits, int Decimals)
{
    /// <summary><c>0.1 to 100, at most 2 decimals</c></summary>
    internal string Hint => $"{LimitTexts.GetHint(Limits)}, at most {Decimals} decimals";

    /// <summary>Null when nothing is wrong. An empty value is an error.</summary>
    internal string? GetError(decimal? value) =>
        LimitTexts.GetErrorOfRequired(Limits, value) ?? LimitTexts.GetErrorOfDecimals(Decimals, value);
}
