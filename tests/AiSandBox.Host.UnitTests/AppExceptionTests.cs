using AiSandBox.SharedKernel;

namespace AiSandBox.Host.UnitTests;

[TestClass]
public sealed class AppExceptionTests
{
    [TestMethod]
    [DataRow(null)]
    [DataRow("")]
    [DataRow(" ")]
    [DataRow("\t\r\n")]
    public void ConstructorThrowsWhenCodeIsBlank(string? code)
    {
        // Assert.Throws accepts derived types: a null code gives ArgumentNullException.
        Assert.Throws<ArgumentException>(() => new TestException(code!));
    }

    [TestMethod]
    public void ConstructorKeepsCode()
    {
        Assert.AreEqual("X", new TestException("X").Code);
    }

    private sealed class TestException(string code) : AppException(code);
}
