using AiSandBox.UI.Web.Shell;

namespace AiSandBox.UI.Web.UnitTests.Shell;

[TestClass]
public sealed class PagingTests
{
    [TestMethod]
    [DataRow(0, 1)]
    [DataRow(1, 1)]
    [DataRow(10, 1)]
    [DataRow(11, 2)]
    [DataRow(25, 3)]
    public void CountsPages(int total, int expected)
    {
        var paging = new Paging(10);

        Assert.IsTrue(paging.Accept(total));

        Assert.AreEqual(expected, paging.PageCount);
    }

    [TestMethod]
    [DataRow(21, true, 3)]
    [DataRow(20, false, 2)]
    [DataRow(3, false, 1)]
    [DataRow(0, false, 1)]
    public void GoesToTheLastPageThatExists(int newTotal, bool stillExists, int expectedPage)
    {
        var paging = new Paging(10);
        paging.Accept(25);
        paging.GoTo(3);
        Assert.AreEqual(20, paging.Skip);

        Assert.AreEqual(stillExists, paging.Accept(newTotal));

        Assert.AreEqual(expectedPage, paging.Page);
        Assert.AreEqual((expectedPage - 1) * 10, paging.Skip);
    }
}
