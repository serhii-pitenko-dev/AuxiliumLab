using AiSandBox.Api.Dtos;
using AiSandBox.UI.Web.Features.Sandbox.Player;

namespace AiSandBox.UI.Web.UnitTests.Features.Sandbox.Player;

[TestClass]
public sealed class MapGeometryTests
{
    [TestMethod]
    [DataRow(640, 480)]
    [DataRow(101.5, 76.125)]
    [DataRow(17, 900)]
    public void CellUnderTheMouseIsRightAtEveryScale(double width, double height)
    {
        var geometry = new MapGeometry(20, 15);
        foreach (var (x, y) in from x in Enumerable.Range(0, 20) from y in Enumerable.Range(0, 15) select (x, y))
        {
            var cell = new PositionDto(x, y);
            var (left, top) = (MapGeometry.GetColumn(cell) * width / 20, geometry.GetRow(cell) * height / 15);
            foreach (var part in new[] { 0.01, 0.5, 0.99 })
            {
                Assert.AreEqual(
                    cell, geometry.GetCell(left + (part * width / 20), top + (part * height / 15), width, height));
            }
        }
    }

    [TestMethod]
    public void OriginIsAtTheBottomLeft()
    {
        var geometry = new MapGeometry(20, 15);
        Assert.AreEqual(new PositionDto(0, 0), geometry.GetCell(0, 300, 400, 300));
        Assert.AreEqual(new PositionDto(19, 14), geometry.GetCell(400, 0, 400, 300));
        Assert.AreEqual((0.5, 14.5), geometry.GetCenter(new PositionDto(0, 0)));
    }

    [TestMethod]
    [DataRow(-0.5, 10, 400, 300)]
    [DataRow(10, 300.5, 400, 300)]
    [DataRow(0, 0, 0, 0)]
    public void OutsideOfTheGridOrWithoutASizeThereIsNoCell(double x, double y, double width, double height) =>
        Assert.IsNull(new MapGeometry(20, 15).GetCell(x, y, width, height));

    [TestMethod]
    public void LargeMapHasFewerLabels()
    {
        Assert.HasCount(20, new MapGeometry(20, 15).GetLabels(20).ToList());
        CollectionAssert.AreEqual(
            new List<int> { 0, 10, 20, 30, 40, 50, 60, 70, 80, 90 }, new MapGeometry(100, 3).GetLabels(100).ToList());
    }
}
