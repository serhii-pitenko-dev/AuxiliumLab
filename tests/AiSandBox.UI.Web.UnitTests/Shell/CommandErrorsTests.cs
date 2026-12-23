using System.Net;
using System.Reflection;
using System.Text;
using System.Text.Json;
using AiSandBox.Api.Dtos;
using AiSandBox.SharedKernel;
using AiSandBox.UI.Web.Api;
using AiSandBox.UI.Web.Features.Series.Executions;
using AiSandBox.UI.Web.Shell;
using Bunit;

namespace AiSandBox.UI.Web.UnitTests.Shell;

/// <summary>
/// Requirement 4 of spec 0005 from the answer of the server to the text on the page: the real client of the API behind a page,
/// with a command that is not the start of a series.
/// </summary>
[TestClass]
public sealed class CommandErrorsTests
{
    private const string Secret = "System.InvalidOperationException: a secret at Program.cs:line 7";
    private const string TraceId = "0af7651916cd43dd8448eb211c80319c";
    private const string NewCode = "CodeOfALaterFeature";

    public static IEnumerable<string> Codes =>
    [
        .. typeof(ErrorCodes).GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(item => item.IsLiteral)
            .Select(item => (string)item.GetRawConstantValue()!),
        NewCode,
    ];

    [TestMethod]
    [DynamicData(nameof(Codes))]
    public async Task CodeIsShownInWordsWithItsTraceIdAndNothingElse(string code)
    {
        var status = code.StartsWith("Database", StringComparison.Ordinal) ? 503 : 409;
        var body = JsonSerializer.Serialize(new
        {
            type = Secret,
            title = Secret,
            detail = Secret,
            status,
            code,
            exception = Secret,
            traceId = $"00-{TraceId}-b7ad6b7169203331-01",
        });
        await using var context = CreateContext(() => new HttpResponseMessage((HttpStatusCode)status)
        {
            Content = new StringContent(body, Encoding.UTF8, "application/problem+json"),
        });
        var page = context.RenderPage<ExecutionsPage>();

        await StopAsync(context, page);

        var entry = context.History.Entries.Single();
        Assert.AreEqual((code, TraceId, NotificationLevel.Error), (entry.Code, entry.TraceId, entry.Level));
        AssertText(entry.Text, code switch
        {
            NewCode => "The request failed. The details are in the log of Host.",
            ErrorCodes.DatabaseNotReady => "Nothing changed.",
            ErrorCodes.DatabaseLost => "Could not confirm",
            _ => ErrorTexts.Get(code),
        });
        await page.Find("[aria-label='Errors and warnings']").ClickAsync();
        page.WaitForAssertion(() => Assert.HasCount(1, page.FindComponent<NotificationDrawer>().FindAll(".mud-alert")));
        Assert.Contains(TraceId, page.Markup);
        Assert.DoesNotContain("secret", page.Markup);
        Assert.DoesNotContain("Program.cs", page.Markup);
    }

    [TestMethod]
    public async Task LostConnectionCannotBeConfirmed()
    {
        await using var context = CreateContext(() => throw new HttpRequestException(Secret));
        var page = context.RenderPage<ExecutionsPage>();

        await StopAsync(context, page);

        AssertText(context.History.Entries.Single().Text, "Could not confirm");
        Assert.DoesNotContain("secret", page.Markup);
    }

    private static void AssertText(string text, string expected)
    {
        Assert.StartsWith("Series 16: ", text);
        Assert.Contains(expected, text);
        Assert.DoesNotContain("secret", text);
    }

    /// <summary>One request, and then the list is read again. Nothing is sent a second time later.</summary>
    private static async Task StopAsync(UiTestContext context, IRenderedComponent<MainLayout> page)
    {
        page.FindAll("tbody button").Single(button => button.TextContent.Trim() == "Stop").Click();

        string[] expected = ["list Series 0 20", "stop 16", "list Series 0 20"];
        page.WaitForAssertion(() => Assert.AreSequenceEqual(
            expected, context.Api.Calls.Where(call => !call.Contains("unfinished", StringComparison.Ordinal))));
        for (var second = 0; second < 60; second++)
        {
            await page.InvokeAsync(() => context.Clock.Advance(TimeSpan.FromSeconds(1)));
        }

        Assert.HasCount(1, context.Api.Calls.Where(call => call == "stop 16"));
    }

    private static UiTestContext CreateContext(Func<HttpResponseMessage> answer)
    {
        var client = new ApiClient(new HttpClient(new FakeServer(answer)) { BaseAddress = new Uri("http://localhost/") });
        var context = new UiTestContext();
        context.Api.Options = _ => Task.FromResult(TestData.Options);
        context.Api.SeriesList = (_, _, _, _) => Task.FromResult(
            new PagedListDto<SeriesDto>([TestData.CreateSeries(16, SeriesStates.Running)], 1));
        context.Api.SeriesCommand = token => client.StopSeriesAsync(16, token);
        return context;
    }

    private sealed class FakeServer(Func<HttpResponseMessage> answer) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            try
            {
                return Task.FromResult(answer());
            }
            catch (HttpRequestException exception)
            {
                return Task.FromException<HttpResponseMessage>(exception);
            }
        }
    }
}
