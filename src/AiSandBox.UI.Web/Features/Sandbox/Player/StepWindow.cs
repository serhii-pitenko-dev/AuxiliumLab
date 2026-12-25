using AiSandBox.Api.Dtos;

namespace AiSandBox.UI.Web.Features.Sandbox.Player;

/// <summary>The steps that the browser keeps for the player: steps in a row, at most <see cref="Capacity"/>.</summary>
internal sealed class StepWindow
{
    public const int Capacity = 1000;

    private readonly List<ViewedStepDto> steps = [];

    /// <summary>The number of the first step, or the one that comes first when there is none.</summary>
    public int First { get; private set; } = 1;

    /// <summary><see cref="First"/> - 1 when there is no step.</summary>
    public int Last => First + steps.Count - 1;

    public int Count => steps.Count;

    public ViewedStepDto this[int number] => steps[number - First];

    public ViewedStepDto? Find(int number) => number >= First && number <= Last ? this[number] : null;

    /// <summary>
    /// Whether the step and all steps of its actor in this turn before it are here, so that its trail is known. 0 is the initial state.
    /// </summary>
    public bool HasTurnUpTo(int number) =>
        First == 1
            ? number >= 0 && number <= Last
            : Find(number) is { } step && !IsSameTurn(steps[0], step);

    /// <summary>
    /// The steps of the actor of this step in its turn, up to it: never those of two actors. Nothing for the initial state.
    /// </summary>
    public IReadOnlyList<ViewedStepDto> GetTurnUpTo(int number)
    {
        if (Find(number) is not { } step)
        {
            return [];
        }

        var first = number;
        while (Find(first - 1) is { } before && IsSameTurn(before, step))
        {
            first--;
        }

        return steps.GetRange(first - First, number - first + 1);
    }

    /// <summary>Other steps, at another place of the episode.</summary>
    /// <param name="first">The number of the first one, also when there is none.</param>
    /// <param name="others">At most <see cref="Capacity"/>.</param>
    public void Replace(int first, IReadOnlyList<ViewedStepDto> others)
    {
        steps.Clear();
        steps.AddRange(others);
        First = first;
    }

    /// <param name="next">The steps from <see cref="Last"/> + 1.</param>
    /// <param name="shown">Steps far from this one are dropped.</param>
    public void Append(IReadOnlyList<ViewedStepDto> next, int shown)
    {
        steps.AddRange(next);
        DropFarFrom(shown);
    }

    /// <param name="previous">The steps up to <see cref="First"/> - 1.</param>
    /// <param name="shown">Steps far from this one are dropped.</param>
    public void Prepend(IReadOnlyList<ViewedStepDto> previous, int shown)
    {
        steps.InsertRange(0, previous);
        First -= previous.Count;
        DropFarFrom(shown);
    }

    /// <summary>An actor makes all its steps of a turn one after another.</summary>
    private static bool IsSameTurn(ViewedStepDto one, ViewedStepDto other) =>
        one.Turn == other.Turn && one.Actor == other.Actor;

    private void DropFarFrom(int shown)
    {
        var tooMany = steps.Count - Capacity;
        if (tooMany <= 0)
        {
            return;
        }

        if (shown - First > Last - shown)
        {
            steps.RemoveRange(0, tooMany);
            First += tooMany;
        }
        else
        {
            steps.RemoveRange(steps.Count - tooMany, tooMany);
        }
    }
}
