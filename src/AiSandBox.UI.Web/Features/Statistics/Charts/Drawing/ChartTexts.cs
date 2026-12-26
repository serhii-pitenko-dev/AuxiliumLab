using System.Globalization;
using AiSandBox.Api.Dtos;
using AiSandBox.UI.Web.Shell;

namespace AiSandBox.UI.Web.Features.Statistics.Charts.Drawing;

/// <summary>Numbers and names in the charts.</summary>
public static class ChartTexts
{
    /// <summary>A longer name is shortened to it.</summary>
    private const int LongestName = 36;

    /// <summary>What stays of the end of a shortened name. Names of models often differ only there.</summary>
    private const int EndOfName = 16;

    /// <summary>From this share on, a percentage is written with a power of 10.</summary>
    private const double HugeShare = 10_000;

    /// <summary>For an attribute of the drawing: with a point, whatever the culture is.</summary>
    public static string Number(double value) => value.ToString("0.##", CultureInfo.InvariantCulture);

    /// <summary>
    /// <c>-150.0%</c>, and <c>-1.23E+30%</c> for a value with which the text would get too long.
    /// </summary>
    /// <param name="share">1 is 100%. Finite.</param>
    public static string Percent(double share)
    {
        if (Math.Abs(share) < HugeShare)
        {
            return Format.Percent(share);
        }

        // Not multiplied by 100: the largest numbers have no room for it.
        var parts = share.ToString("0.00E+0", CultureInfo.InvariantCulture).Split('E');
        return $"{parts[0]}E+{int.Parse(parts[1], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture) + 2}%";
    }

    /// <summary><c>40%</c>, for the lines of the grid.</summary>
    public static string PercentLabel(double share) => $"{(Math.Round(100 * share) + 0.0).ToString("0", Format.Culture)}%";

    /// <summary>With as many decimals as the steps of the axis need.</summary>
    public static string Label(double value, double step)
    {
        var decimals = Math.Clamp((int)-Math.Floor(Math.Log10(step) + 1e-9), 0, 10);
        return (Math.Round(value, decimals) + 0.0).ToString($"N{decimals}", Format.Culture);
    }

    /// <summary>For a line of the grid: <c>1 h 30 min</c>, <c>2 h</c>, <c>0.5 s</c>.</summary>
    public static string TimeLabel(double milliseconds)
    {
        var time = TimeSpan.FromMilliseconds(milliseconds);
        string?[] parts =
        [
            time.Days > 0 ? $"{Format.Count(time.Days)} d" : null,
            time.Hours > 0 ? $"{time.Hours} h" : null,
            time.Minutes > 0 ? $"{time.Minutes} min" : null,
            time.Seconds + time.Milliseconds > 0
                ? $"{(time.Seconds + (time.Milliseconds / 1000.0)).ToString("0.###", Format.Culture)} s"
                : null,
        ];
        var text = string.Join(' ', parts.OfType<string>());
        return text is "" ? "0" : text;
    }

    /// <summary><c>12.3 s</c>, from a minute on as the running time of a training.</summary>
    public static string Time(double milliseconds) => milliseconds < 60_000
        ? $"{Format.OneDecimal(milliseconds / 1000)} s"
        : Format.Duration((long)(milliseconds / 1000));

    /// <summary>
    /// <c>A long name of a tr…ends differently, id 12</c>. The id is always whole.
    /// </summary>
    public static string GetShortName(string name, long id, string mark = "") => $"{Shorten(name)}{mark}, id {id}";

    /// <summary>The same with the whole name.</summary>
    public static string GetFullName(string name, long id, string mark = "") => $"{name}{mark}, id {id}";

    /// <summary>In the middle, so that names that differ only at the end can be told apart.</summary>
    public static string Shorten(string name)
    {
        if (name.Length <= LongestName)
        {
            return name;
        }

        var (first, last) = (LongestName - EndOfName - 1, name.Length - EndOfName);
        // Not through the middle of a character of two parts.
        first -= char.IsHighSurrogate(name[first - 1]) ? 1 : 0;
        last += char.IsLowSurrogate(name[last]) ? 1 : 0;
        return $"{name[..first]}…{name[last..]}";
    }

    /// <param name="side">One of <see cref="ActorSides"/>.</param>
    public static string GetSide(string side) => side == ActorSides.Hero ? "hero" : "enemies";
}
