using System.Net;
using System.Text.Json;
using AiSandBox.SharedKernel;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace AiSandBox.Host.UnitTests;

[TestClass]
public sealed class ErrorHandlingTests
{
    public required TestContext TestContext { get; init; }

    [TestMethod]
    public async Task AppExceptionReturnsBadRequestWithItsCode()
    {
        var body = await GetProblemAsync("/api/throwing/app-exception?code=X", HttpStatusCode.BadRequest);

        Assert.AreEqual("X", ReadCode(body));
    }

    [TestMethod]
    public async Task OtherExceptionReturnsServerErrorWithoutDetails()
    {
        var body = await GetProblemAsync("/api/throwing/other-exception?message=secret", HttpStatusCode.InternalServerError);

        Assert.AreEqual("Unexpected", ReadCode(body));
        Assert.DoesNotContain("secret", body);
        Assert.DoesNotContain(nameof(InvalidOperationException), body);
        // Every frame of a stack trace of the failing action names its controller.
        Assert.DoesNotContain(nameof(ThrowingController), body);
    }

    private async Task<string> GetProblemAsync(string path, HttpStatusCode expectedStatus)
    {
        await using var factory = new WebApplicationFactory<Program>();
        await using var throwingFactory = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.AddControllers().AddApplicationPart(typeof(ThrowingController).Assembly)));
        using var client = throwingFactory.CreateClient();

        using var response = await client.GetAsync(path, TestContext.CancellationToken);

        Assert.AreEqual(expectedStatus, response.StatusCode);
        Assert.AreEqual("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        return await response.Content.ReadAsStringAsync(TestContext.CancellationToken);
    }

    private static string? ReadCode(string body)
    {
        using var problem = JsonDocument.Parse(body);
        return problem.RootElement.GetProperty("code").GetString();
    }
}

[ApiController]
[Route("api/throwing")]
public sealed class ThrowingController : ControllerBase
{
    [HttpGet("app-exception")]
    public IActionResult ThrowAppException() => throw new TestAppException(Request.Query["code"].ToString());

    [HttpGet("other-exception")]
    public IActionResult ThrowOtherException() => throw new InvalidOperationException(Request.Query["message"].ToString());

    private sealed class TestAppException(string code) : AppException(code);
}
