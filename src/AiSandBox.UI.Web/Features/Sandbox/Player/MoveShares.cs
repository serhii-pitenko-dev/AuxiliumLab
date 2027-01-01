using AiSandBox.Api.Dtos;
using AiSandBox.UI.Web.Api;

namespace AiSandBox.UI.Web.Features.Sandbox.Player;

/// <param name="Action">One of <see cref="StepActions"/>.</param>
/// <param name="Sign">An arrow, or a dot for stay.</param>
/// <param name="Percent">In words, see <see cref="MoveShares.GetPercent"/>.</param>
internal sealed record MoveShare(string Action, string Sign, string Percent);

/// <summary>The probabilities of the nine actions at a move, in words.</summary>
internal static class MoveShares
{
    /// <summary>In the order of <see cref="ViewedStepDto.Probabilities"/>.</summary>
    private static readonly (string Action, string Sign)[] Actions =
    [
        (StepActions.Up, "↑"),
        (StepActions.Down, "↓"),
        (StepActions.Left, "←"),
        (StepActions.Right, "→"),
        (StepActions.Stay, "•"),
        (StepActions.UpLeft, "↖"),
        (StepActions.UpRight, "↗"),
        (StepActions.DownLeft, "↙"),
        (StepActions.DownRight, "↘"),
    ];

    /// <param name="probabilities">Nine whole percents.</param>
    public static IReadOnlyList<MoveShare> Get(IReadOnlyList<int> probabilities) =>
        [.. Actions.Zip(probabilities, (action, percent) => new MoveShare(action.Action, action.Sign, GetPercent(percent)))];

    /// <summary><c>12%</c>. 0 was rounded, so it is <c>&lt;1%</c>.</summary>
    public static string GetPercent(int percent) => percent == 0 ? "<1%" : $"{percent}%";

    /// <summary><c>up 12%, down &lt;1%, ...</c></summary>
    public static string GetText(IReadOnlyList<MoveShare> shares) =>
        string.Join(", ", shares.Select(share => $"{share.Action} {share.Percent}"));
}
