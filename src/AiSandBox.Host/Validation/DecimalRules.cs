namespace AiSandBox.Host.Validation;

internal static class DecimalRules
{
    public static string GetMessage(int decimals) => $"Must have at most {decimals} decimals.";

    /// <summary>Accepts null. Zeros at the end do not count.</summary>
    public static bool HasAtMost(decimal? number, int decimals) =>
        number is not { } value || decimal.Round(value, decimals) == value;
}
