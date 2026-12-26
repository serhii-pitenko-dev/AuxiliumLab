using AiSandBox.UI.Web.Features.Statistics.Charts.Drawing;

namespace AiSandBox.UI.Web.UnitTests.Features.Statistics.Charts;

[TestClass]
public sealed class ChartScaleTests
{
    [TestMethod]
    [DataRow(-0.35, 0.12, -0.4, 0.2, 0.1)]
    [DataRow(12.0, 47.0, 10.0, 50.0, 10.0)]
    [DataRow(-7.0, -3.0, -7.0, -3.0, 1.0)]
    [DataRow(0.0, 1.24, 0.0, 1.5, 0.5)]
    [DataRow(50.0, 50.0, 44.0, 56.0, 2.0)]
    [DataRow(0.0, 0.0, -1.0, 1.0, 0.5)]
    public void AxisFitsTheData(double min, double max, double first, double last, double step)
    {
        var scale = ChartScale.Fit(min, max, 5);

        Assert.AreEqual(first, scale.Min, 1e-9);
        Assert.AreEqual(last, scale.Max, 1e-9);
        Assert.AreEqual(step, scale.Step, 1e-9);
        Assert.AreEqual(first, scale.GetTicks()[0], 1e-9);
        Assert.AreEqual(last, scale.GetTicks()[^1], 1e-9);
    }

    [TestMethod]
    [DataRow(-1.0, 0.0)]
    [DataRow(0.5, 75.0)]
    [DataRow(1.0, 100.0)]
    [DataRow(-1e300, 0.0)]
    [DataRow(double.MinValue, 0.0)]
    [DataRow(1.0000001, 100.0)]
    public void ValueOutsideOfTheRangeIsOnTheEdge(double value, double position) =>
        Assert.AreEqual(position, new ChartScale(-1, 1, 0.5).GetPosition(value, 100), 1e-9);

    [TestMethod]
    [DataRow(101.0, 5, "0, 50, 100")]
    [DataRow(2.0, 10, "0, 1, 2")]
    [DataRow(0.0, 5, "0, 1")]
    [DataRow(25_000.0, 5, "0, 5,000, 10,000, 15,000, 20,000, 25,000")]
    public void CountsBeginAtZeroAndHaveWholeSteps(double max, int steps, string labels)
    {
        var scale = ChartScale.FromZero(max, steps);
        Assert.AreEqual(labels, string.Join(", ", scale.GetTicks().Select(value => ChartTexts.Label(value, scale.Step))));
    }

    /// <summary>The drawing is 800 wide, and its field ends at 780.</summary>
    [TestMethod]
    [DataRow(780.0, "7,000,000", 768.5)]
    [DataRow(780.0, "10 s", 780.0)]
    [DataRow(700.0, "7,000,000", 700.0)]
    public void LongLabelAtTheEndIsNotCut(double line, string text, double middle) =>
        Assert.AreEqual(middle, new ChartArea(800).GetLabelX(new AxisLabel(line, text)), 1e-9);

    [TestMethod]
    [DataRow(200.0, 2, "0, 0.1 s, 0.2 s")]
    [DataRow(9_000.0, 5, "0, 2 s, 4 s, 6 s, 8 s")]
    [DataRow(100_000.0, 4, "0, 30 s, 1 min, 1 min 30 s")]
    [DataRow(16_200_000.0, 3, "0, 2 h, 4 h")]
    [DataRow(5_400_000.0, 3, "0, 30 min, 1 h, 1 h 30 min")]
    [DataRow(864_000_000.0, 5, "0, 2 d, 4 d, 6 d, 8 d, 10 d")]
    public void TimeHasStepsOfAClock(double max, int steps, string labels) => Assert.AreEqual(
        labels, string.Join(", ", ChartScale.TimeFromZero(max, steps).GetTicks().Select(ChartTexts.TimeLabel)));
}
