using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc.Testing;

namespace AiSandBox.Host.UnitTests;

[TestClass]
public sealed partial class ClientRoutingTests
{
    private const string ClientPageMarker = """<div id="app">""";

    public required TestContext TestContext { get; init; }

    [TestMethod]
    [DataRow("/")]
    [DataRow("/some/client/route")]
    [DataRow("/apiary")]
    [DataRow("/a.b/c")]
    public async Task ClientRouteReturnsClientPageWithLoadableScript(string path)
    {
        await using var factory = new WebApplicationFactory<Program>();
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(path, TestContext.CancellationToken);

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        Assert.AreEqual("text/html", response.Content.Headers.ContentType?.MediaType);
        var page = await response.Content.ReadAsStringAsync(TestContext.CancellationToken);
        Assert.Contains(ClientPageMarker, page);

        var script = FrameworkScript().Match(page);
        Assert.IsTrue(script.Success, "The page names no Blazor framework script.");
        // The page has <base href="/">, so its relative URLs start at the root.
        using var scriptResponse = await client.GetAsync("/" + script.Groups["src"].Value, TestContext.CancellationToken);
        Assert.AreEqual(HttpStatusCode.OK, scriptResponse.StatusCode);
        Assert.AreEqual("text/javascript", scriptResponse.Content.Headers.ContentType?.MediaType);
    }

    [TestMethod]
    public async Task HeadOnClientRouteReturnsHeadersOfGetAndEmptyBody()
    {
        const string path = "/some/client/route";
        await using var factory = new WebApplicationFactory<Program>();
        using var client = factory.CreateClient();
        using var get = await client.GetAsync(path, TestContext.CancellationToken);
        using var request = new HttpRequestMessage(HttpMethod.Head, path);

        using var head = await client.SendAsync(request, TestContext.CancellationToken);

        Assert.AreEqual(HttpStatusCode.OK, head.StatusCode);
        Assert.IsNotNull(head.Content.Headers.ContentType);
        Assert.AreEqual(get.Content.Headers.ContentType, head.Content.Headers.ContentType);
        Assert.IsEmpty(await head.Content.ReadAsByteArrayAsync(TestContext.CancellationToken));
    }

    [TestMethod]
    [DataRow("/api")]
    [DataRow("/api/")]
    [DataRow("/api/unknown")]
    [DataRow("/missing.js")]
    public async Task UnknownApiPathOrFileReturnsNotFound(string path)
    {
        await using var factory = new WebApplicationFactory<Program>();
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(path, TestContext.CancellationToken);

        Assert.AreEqual(HttpStatusCode.NotFound, response.StatusCode);
        Assert.DoesNotContain(
            ClientPageMarker,
            await response.Content.ReadAsStringAsync(TestContext.CancellationToken));
    }

    [GeneratedRegex("""<script src="(?<src>_framework/blazor\.webassembly[^"]*\.js)">""")]
    private static partial Regex FrameworkScript();
}
