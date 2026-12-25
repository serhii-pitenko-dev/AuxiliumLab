using AiSandBox.UI.Web.Shell;
using AngleSharp.Dom;
using Bunit;

namespace AiSandBox.UI.Web.UnitTests;

/// <summary>Finds what a user sees on a page.</summary>
internal static class PageParts
{
    extension(IRenderedComponent<MainLayout> page)
    {
        public IElement GetInput(string label) =>
            page.Find($"#{page.FindAll("label").Single(item => item.TextContent.Trim() == label).GetAttribute("for")}");

        public Task SetAsync(string label, string value) => page.GetInput(label).ChangeAsync(value);

        public string? GetValue(string label) => page.GetInput(label).GetAttribute("value");

        public bool HasButton(string text) => page.FindAll("button").Any(button => button.TextContent.Trim() == text);

        public IElement GetButton(string text) =>
            page.FindAll("button").Single(button => button.TextContent.Trim() == text);

        /// <summary>Not the asynchronous Click: it waits for the end of the command.</summary>
        public void Click(string text) => page.GetButton(text).Click();

        public void ClickDialog(string text) =>
            page.FindAll(".mud-dialog button").Single(button => button.TextContent.Trim() == text).Click();

        /// <summary>The texts of the cells of a table, row by row.</summary>
        public string[][] GetRows(string table) =>
        [
            .. page.FindAll($"{table} tbody tr").Select(row => row.Children
                .Select(cell => string.Join(' ', cell.TextContent.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)))
                .ToArray()),
        ];
    }

    /// <summary>In parts, so that every wait that ends in this time begins the next one.</summary>
    public static async Task AdvanceAsync(this UiTestContext context, IRenderedComponent<MainLayout> page, int seconds)
    {
        for (var second = 0; second < seconds; second++)
        {
            await page.InvokeAsync(() => context.Clock.Advance(TimeSpan.FromSeconds(1)));
        }
    }
}
