using AiSandBox.UI.Web.Shell;
using Microsoft.Extensions.Time.Testing;

namespace AiSandBox.UI.Web.UnitTests.Shell;

[TestClass]
public sealed class NotificationHistoryTests
{
    private readonly FakeTimeProvider clock = new(TestData.Now);
    private readonly NotificationHistory history;

    public NotificationHistoryTests() => history = new NotificationHistory(clock);

    [TestMethod]
    public void KeepsTheLastHundredNewestFirstAndCountsAll()
    {
        for (var number = 1; number <= 105; number++)
        {
            history.Add(number % 2 == 0 ? NotificationLevel.Error : NotificationLevel.Warning, $"{number}");
        }

        CollectionAssert.AreEqual(
            Enumerable.Range(6, 100).Reverse().Select(number => $"{number}").ToArray(),
            history.Entries.Select(entry => entry.Text).ToArray());
        Assert.AreEqual(105, history.Unread);
    }

    [TestMethod]
    public void CountsSinceItWasOpened()
    {
        history.Add(NotificationLevel.Error, "first");
        history.MarkRead();
        Assert.AreEqual(0, history.Unread);
        Assert.HasCount(1, history.Entries);

        history.Add(NotificationLevel.Error, "second", "Code", "trace");

        Assert.AreEqual(1, history.Unread);
        Assert.AreEqual(
            new Notification(TestData.Now, NotificationLevel.Error, "second", "Code", "trace"), history.Entries.First());
    }

    [TestMethod]
    public void ClearEmptiesIt()
    {
        var changes = 0;
        history.Add(NotificationLevel.Error, "first");
        history.Changed += () => changes++;

        history.Clear();

        Assert.IsEmpty(history.Entries);
        Assert.AreEqual(0, history.Unread);
        Assert.AreEqual(1, changes);
    }
}
