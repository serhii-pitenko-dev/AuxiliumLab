using AiSandBox.UI.Web.Features.Sandbox.Player;

namespace AiSandBox.UI.Web.UnitTests.Features.Sandbox.Player;

/// <summary>Spec 0023, requirement 19.</summary>
[TestClass]
public sealed class MoveSharesTests
{
    [TestMethod]
    [DataRow(0, "<1%")]
    [DataRow(1, "1%")]
    [DataRow(100, "100%")]
    public void ZeroIsOnlyLessThanOne(int percent, string expected) => Assert.AreEqual(expected, MoveShares.GetPercent(percent));

    [TestMethod]
    public void NumbersBelongToTheActionsInTheFixedOrderAndAreNotCorrected()
    {
        Assert.AreEqual(
            "up 1%, down 2%, left 3%, right 4%, stay 5%, up-left 6%, up-right 7%, down-left 8%, down-right <1%",
            MoveShares.GetText(MoveShares.Get([1, 2, 3, 4, 5, 6, 7, 8, 0])));
        Assert.IsTrue(MoveShares.Get([11, 11, 11, 11, 11, 11, 11, 11, 11]).All(share => share.Percent == "11%"));
    }
}
