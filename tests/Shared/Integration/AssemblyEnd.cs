namespace AiSandBox.IntegrationTests;

[TestClass]
public static class AssemblyEnd
{
    [AssemblyCleanup]
    public static Task RemoveSharedServer() => PostgresServer.DisposeSharedAsync();
}
