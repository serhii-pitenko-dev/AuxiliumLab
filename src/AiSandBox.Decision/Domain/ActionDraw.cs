using AiSandBox.Simulation.Contracts;

namespace AiSandBox.Decision.Domain;

/// <summary>
/// From the numbers of a model to an action. The model numbers the actions from 0, in the order of <see cref="ActorAction"/>,
/// which starts with 1.
/// </summary>
internal static class ActionDraw
{
    public const int ActionCount = 9;

    private const int FirstAction = (int)ActorAction.Up;

    /// <summary>How many different numbers a random number can be.</summary>
    private const double RandomNumbers = 1L << 32;

    /// <summary>The softmax of the numbers of the model. They must be finite.</summary>
    public static void ToProbabilities(ReadOnlySpan<float> logits, Span<double> probabilities)
    {
        // Without the largest one the exponential function of a large number would be infinite.
        double largest = logits[0];
        foreach (var logit in logits)
        {
            largest = Math.Max(largest, logit);
        }

        var sum = 0.0;
        for (var index = 0; index < logits.Length; index++)
        {
            probabilities[index] = Math.Exp(logits[index] - largest);
            sum += probabilities[index];
        }

        for (var index = 0; index < logits.Length; index++)
        {
            probabilities[index] /= sum;
        }
    }

    /// <summary>
    /// The first action whose probability, together with those of the actions before it, is above the random number.
    /// </summary>
    /// <param name="randomNumber">Divided by 2^32, so it counts as a number from 0 to below 1.</param>
    public static ActorAction Choose(ReadOnlySpan<double> probabilities, uint randomNumber)
    {
        var drawn = randomNumber / RandomNumbers;
        var sum = 0.0;
        for (var index = 0; index < probabilities.Length; index++)
        {
            sum += probabilities[index];
            if (sum > drawn)
            {
                return (ActorAction)(FirstAction + index);
            }
        }

        // The sum of all can be a little below 1, because it is rounded.
        return (ActorAction)(FirstAction + probabilities.Length - 1);
    }

    /// <summary>Only to be shown: each rounded to a whole percent, a half up, and not corrected to a sum of 100.</summary>
    /// <param name="probabilities">Of all <see cref="ActionCount"/> actions.</param>
    public static MoveProbabilities ToPercents(ReadOnlySpan<double> probabilities)
    {
        return new MoveProbabilities(
            ToPercent(probabilities[0]),
            ToPercent(probabilities[1]),
            ToPercent(probabilities[2]),
            ToPercent(probabilities[3]),
            ToPercent(probabilities[4]),
            ToPercent(probabilities[5]),
            ToPercent(probabilities[6]),
            ToPercent(probabilities[7]),
            ToPercent(probabilities[8]));

        static byte ToPercent(double probability) => (byte)Math.Round(probability * 100, MidpointRounding.AwayFromZero);
    }
}
