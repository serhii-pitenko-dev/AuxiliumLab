using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;

namespace AiSandBox.Host.UnitTests;

[TestClass]
public sealed class HealthEndpointTests
{
    public required TestContext TestContext { get; init; }

    [TestMethod]
    public async Task GetHealthReturnsHealthyStatus()
    {
        await using var factory = new WebApplicationFactory<Program>();
        using var client = factory.CreateClient();

        using var response = await client.GetAsync("/api/health", TestContext.CancellationToken);

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        Assert.AreEqual("application/json", response.Content.Headers.ContentType?.MediaType);
        Assert.AreEqual(
            """{"status":"Healthy"}""",
            await response.Content.ReadAsStringAsync(TestContext.CancellationToken));
    }
}
