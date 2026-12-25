using AiSandBox.Api.Dtos;
using AiSandBox.UI.Web.Features.Sandbox.Player;

namespace AiSandBox.UI.Web.UnitTests.Features.Sandbox.Player;

[TestClass]
public sealed class CellSetTests
{
    /// <summary>The map has more than 64 cells, so the parts of the set end within a row.</summary>
    [TestMethod]
    public void ChangesGiveTheRightRunsAndLeaveTheOldSetAsItWas()
    {
        var none = new CellSet(30, 5);
        var some = none.With([new(2, 0, 29), new(4, 28, 29), new(0, 3, 3)]);
        var fewer = some.Without([new(2, 3, 5), new(1, 0, 29), new(4, 29, 29)]);

        Assert.IsEmpty(none.GetRuns());
        Assert.AreSequenceEqual<CellRunDto>([new(0, 3, 3), new(2, 0, 29), new(4, 28, 29)], some.GetRuns());
        Assert.AreSequenceEqual<CellRunDto>([new(0, 3, 3), new(2, 0, 2), new(2, 6, 29), new(4, 28, 28)], fewer.GetRuns());
        Assert.AreSequenceEqual(some.GetRuns(), fewer.With([new(4, 29, 29), new(2, 3, 5)]).GetRuns());
    }

    [TestMethod]
    public void SetIsTheSameObjectWhenNothingChanges()
    {
        var cells = new CellSet(10, 10).With([new(3, 2, 6)]);

        Assert.AreSame(cells, cells.With([]));
        Assert.AreSame(cells, cells.With([new(3, 3, 4)]));
        Assert.AreSame(cells, cells.Without([new(3, 7, 9), new(4, 2, 6)]));
    }
}
