using System.Globalization;

namespace AiSandBox.UI.Web.Shell;

/// <summary>Numbers and times as the UI shows them, in the English format whatever the language of the browser is.</summary>
internal static class Format
{
    /// <summary>For a value that is not there.</summary>
    public const string None = "—";

    public static readonly CultureInfo Culture = CultureInfo.GetCultureInfo("en-US");

    /// <summary>
    /// For a field with decimals: 1,5 is an error. In <see cref="Culture"/> the comma separates thousands, so it would be 15.
    /// </summary>
    public static readonly CultureInfo PointOnly = CreatePointOnly();

    /// <summary>1,234. Not for ids and seeds, which are written without separators.</summary>
    public static string Count(int value) => Count((long)value);

    /// <inheritdoc cref="Count(int)"/>
    public static string Count(long value) => value.ToString("N0", Culture);

    /// <summary>1,234.5</summary>
    public static string OneDecimal(double value) => Round(value, 1).ToString("N1", Culture);

    /// <summary>1.23</summary>
    public static string TwoDecimals(double value) => Round(value, 2).ToString("N2", Culture);

    /// <summary>-0.00167: at most three digits after the zeros at the beginning, never as 1.67E-03.</summary>
    public static string ThreeDigits(decimal value)
    {
        var digits = value.ToString("G3", CultureInfo.InvariantCulture);
        return decimal.Parse(digits, NumberStyles.Float, CultureInfo.InvariantCulture).ToString("0.############", Culture);
    }

    /// <summary>61.5%</summary>
    /// <param name="share">0 to 1.</param>
    public static string Percent(double share) => $"{OneDecimal(100 * share)}%";

    /// <summary>Dec 23, 2026 14:05:09, in the given time zone.</summary>
    public static string LocalTime(DateTimeOffset value, TimeZoneInfo zone) =>
        TimeZoneInfo.ConvertTime(value, zone).ToString("MMM d, yyyy HH:mm:ss", Culture);

    /// <summary>The two largest units: 45 s, 5 min 3 s, 2 h 5 min, 3 d 4 h.</summary>
    public static string Duration(long seconds)
    {
        var value = TimeSpan.FromSeconds(seconds);
        return value switch
        {
            { TotalMinutes: < 1 } => $"{value.Seconds} s",
            { TotalHours: < 1 } => $"{value.Minutes} min {value.Seconds} s",
            { TotalDays: < 1 } => $"{value.Hours} h {value.Minutes} min",
            _ => string.Create(Culture, $"{value.Days:N0} d {value.Hours} h"),
        };
    }

    /// <summary>
    /// A time that can be far below a second, with three significant digits: 0.0123 s, 1.50 s, 59.9 s. From 1 minute on, also when
    /// it is only rounded to it, like <see cref="Duration"/>.
    /// </summary>
    public static string ShortDuration(double seconds)
    {
        if (seconds < 0.001)
        {
            return "less than 0.001 s";
        }

        if (seconds >= 60)
        {
            return Duration((long)seconds);
        }

        // Twice, because 9.996 gets a digit more in front of the point.
        var value = Round((decimal)seconds);
        value = Round(value);
        return value < 60 ? $"{value.ToString($"F{GetDecimals(value)}", Culture)} s" : Duration(60);

        static decimal Round(decimal value) => Math.Round(value, GetDecimals(value), MidpointRounding.AwayFromZero);

        static int GetDecimals(decimal value) => value switch
        {
            < 0.01m => 5,
            < 0.1m => 4,
            < 1 => 3,
            < 10 => 2,
            _ => 1,
        };
    }

    private static CultureInfo CreatePointOnly()
    {
        var culture = (CultureInfo)Culture.Clone();
        // Parsing accepts the separators of both kinds of numbers.
        culture.NumberFormat.NumberGroupSeparator = " ";
        culture.NumberFormat.CurrencyGroupSeparator = " ";
        return CultureInfo.ReadOnly(culture);
    }

    /// <summary>
    /// A half goes up, also when it is exact: the number format alone makes 2.2 of 2.25. The added 0 makes 0 of -0, which would be
    /// written with its sign.
    /// </summary>
    private static double Round(double value, int decimals) =>
        Math.Round(value, decimals, MidpointRounding.AwayFromZero) + 0.0;
}
