using Bunit;

// Tests of this project share no state.
[assembly: Parallelize(Scope = ExecutionScope.MethodLevel)]

namespace AiSandBox.UI.Web.UnitTests;

[TestClass]
public static class MSTestSettings
{
    /// <summary>
    /// Only ends a test that would hang. The limit of bUnit is one second, which a computer that runs all test projects at once
    /// can exceed without a fault.
    /// </summary>
    [AssemblyInitialize]
    public static void SetHangLimit(Microsoft.VisualStudio.TestTools.UnitTesting.TestContext _) => BunitContext.DefaultWaitTimeout = TimeSpan.FromSeconds(30);
}
