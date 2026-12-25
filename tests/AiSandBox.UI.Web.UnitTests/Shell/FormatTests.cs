using System.Globalization;
using AiSandBox.Api.Dtos;
using AiSandBox.UI.Web.Shell;

namespace AiSandBox.UI.Web.UnitTests.Shell;

[TestClass]
public sealed class FormatTests
{
    [TestMethod]
    public void NumbersAndTimesAreEnglishInEveryCulture()
    {
        var before = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("uk-UA");
        try
        {
            Assert.AreEqual("1,234,567", Format.Count(1_234_567));
            Assert.AreEqual("1,234.6", Format.OneDecimal(1234.56));
            Assert.AreEqual("1,157 d 9 h", Format.Duration(99_999_999));
            Assert.AreEqual(
                "Dec 23, 2026 14:00:00",
                Format.LocalTime(TestData.Now, TimeZoneInfo.CreateCustomTimeZone("two", TimeSpan.FromHours(2), null, null)));
            Assert.AreEqual("1 to 1,000,000", LimitTexts.GetHint(new LimitsDto(1, 1_000_000, null)));
        }
        finally
        {
            CultureInfo.CurrentCulture = before;
        }
    }

    [TestMethod]
    [DataRow(0, "0.0", "0.00", "0.0%")]
    [DataRow(2.25, "2.3", "2.25", "225.0%")]
    [DataRow(0.125, "0.1", "0.13", "12.5%")]
    [DataRow(0.99996, "1.0", "1.00", "100.0%")]
    public void FiguresAreRounded(double value, string oneDecimal, string twoDecimals, string percent)
    {
        Assert.AreEqual(oneDecimal, Format.OneDecimal(value));
        Assert.AreEqual(twoDecimals, Format.TwoDecimals(value));
        Assert.AreEqual(percent, Format.Percent(value));
    }

    [TestMethod]
    [DataRow("0", "0")]
    [DataRow("-0.0016666667", "-0.00167")]
    [DataRow("-0.0000005", "-0.0000005")]
    [DataRow("-100", "-100")]
    public void SmallNumberKeepsThreeDigits(string value, string expected) =>
        Assert.AreEqual(expected, Format.ThreeDigits(decimal.Parse(value, CultureInfo.InvariantCulture)));

    [TestMethod]
    [DataRow(0L, "0 s")]
    [DataRow(59L, "59 s")]
    [DataRow(60L, "1 min 0 s")]
    [DataRow(3599L, "59 min 59 s")]
    [DataRow(7500L, "2 h 5 min")]
    [DataRow(273_600L, "3 d 4 h")]
    public void DurationHasTwoUnits(long seconds, string expected) =>
        Assert.AreEqual(expected, Format.Duration(seconds));

    [TestMethod]
    [DataRow(null, null)]
    [DataRow(1, null)]
    [DataRow(24, null)]
    [DataRow(0, "Must be 1 to 24.")]
    [DataRow(25, "Must be 1 to 24.")]
    public void ValueOutsideItsLimitsHasAnError(int? value, string? expected) =>
        Assert.AreEqual(expected, LimitTexts.GetError(new LimitsDto(1, 24, 12), value));
}
