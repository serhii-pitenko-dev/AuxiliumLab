using AiSandBox.UI.Web.Features.Statistics.Charts.Drawing;

namespace AiSandBox.UI.Web.UnitTests.Features.Statistics.Charts;

[TestClass]
public sealed class ChartTextsTests
{
    [TestMethod]
    [DataRow(1 / 3.0, "33.3%")]
    [DataRow(-1.5, "-150.0%")]
    [DataRow(-0.0001, "0.0%")]
    [DataRow(-1.234e30, "-1.23E+32%")]
    [DataRow(double.MinValue, "-1.80E+310%")]
    public void PercentStaysShort(double share, string text) => Assert.AreEqual(text, ChartTexts.Percent(share));

    [TestMethod]
    [DataRow(12_345.0, "12.3 s")]
    [DataRow(303_000.0, "5 min 3 s")]
    public void TimeIsInWords(double milliseconds, string text) => Assert.AreEqual(text, ChartTexts.Time(milliseconds));

    [TestMethod]
    public void LongNamesThatDifferOnlyAtTheEndCanBeToldApart()
    {
        var name = new string('a', 60);

        Assert.AreEqual($"{new string('a', 19)}…{new string('a', 15)}1, id 7", ChartTexts.GetShortName(name + "1", 7));
        Assert.AreEqual($"{new string('a', 19)}…{new string('a', 15)}2, id 8", ChartTexts.GetShortName(name + "2", 8));
        Assert.AreEqual($"{name}1, id 7", ChartTexts.GetFullName(name + "1", 7));
        Assert.AreEqual("short, id 9", ChartTexts.GetShortName("short", 9));
    }

    /// <summary>A character of two parts is never cut.</summary>
    [TestMethod]
    [DataRow(0)]
    [DataRow(1)]
    public void ShortNameHasOnlyWholeCharacters(int offset)
    {
        var text = ChartTexts.Shorten(new string('x', offset) + string.Concat(Enumerable.Repeat("\U0001F600", 40)));

        Assert.DoesNotContain('\uFFFD', System.Text.Encoding.UTF8.GetString(System.Text.Encoding.UTF8.GetBytes(text)));
    }

    [TestMethod]
    public void ColoursAreGivenInTheirOrderAndTheHatchingsAfterThem()
    {
        Assert.AreEqual(1, ChartColors.GetFree([0, 2]));
        Assert.AreEqual(10, ChartColors.GetFree(Enumerable.Range(0, 10)));
        Assert.AreEqual("#257de0", ChartColors.GetFill(0));
        Assert.AreEqual("url(#chart-hatching-10)", ChartColors.GetFill(10));
        Assert.IsFalse(ChartColors.IsCrossed(19));
        Assert.IsTrue(ChartColors.IsCrossed(20));
    }
}
