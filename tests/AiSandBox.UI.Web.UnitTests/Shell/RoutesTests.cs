using AiSandBox.UI.Web.Shell;

namespace AiSandBox.UI.Web.UnitTests.Shell;

[TestClass]
public sealed class RoutesTests
{
    /// <summary>Spec 0022.</summary>
    [TestMethod]
    public void AddressesOfExperiments()
    {
        Assert.AreEqual("/experiments/7", Routes.GetExperiment(7));
        Assert.AreEqual("/trainings/start?likeExperiment=7", Routes.GetStartTrainingLikeExperiment(7));
        Assert.AreEqual("/charts?training=3", Routes.GetTrainingCharts(3));
        Assert.AreEqual("/charts?training=5&training=3", Routes.GetTrainingCharts([5, 3]));
    }
}
