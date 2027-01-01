using AiSandBox.SharedKernel;
using AiSandBox.UI.Web.Features.EpisodeForms;
using AiSandBox.UI.Web.Features.Sandbox.Player;
using AiSandBox.UI.Web.Shell;
using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components;
using MudBlazor;

namespace AiSandBox.UI.Web.UnitTests;

/// <summary>Finds what a user sees on a page.</summary>
internal static class PageParts
{
    extension<T>(IRenderedComponent<T> part)
        where T : IComponent
    {
        /// <summary>The fields with this full label: compact ones show a shorter one, and have it for screen readers.</summary>
        public IReadOnlyList<IElement> GetInputs(string label)
        {
            var ids = part.FindAll("label").Where(item => item.TextContent.Trim() == label)
                .Select(item => item.GetAttribute("for")).ToHashSet();
            return
            [
                .. part.FindAll("input").Where(input => input.GetAttribute("aria-label") is { } name
                    ? name == label
                    : input.Id is { } id && ids.Contains(id)),
            ];
        }

        public IElement GetInput(string label) => part.GetInputs(label).Single();

        /// <summary>The hint or error that a screen reader reads with the field, after the explanation of the setting.</summary>
        public IElement GetDescription(string label) =>
            part.GetDescriptions(part.GetInput(label)).Single(item => !item.HasAttribute("hidden"));

        /// <summary>What a screen reader reads about a setting: its explanation.</summary>
        public string GetExplanation(IElement element) =>
            part.GetDescriptions(element).Single(item => item.HasAttribute("hidden")).TextContent;

        private IElement[] GetDescriptions(IElement element) =>
        [
            .. (element.GetAttribute("aria-describedby") ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .SelectMany(id => part.FindAll($"[id='{id}']")),
        ];

        /// <summary>The hint is there for screen readers, but seen only while the field has the focus.</summary>
        public bool IsHintOnlyWithFocus(string label) =>
            part.GetDescription(label).Closest(".mud-input-helper-onfocus") is not null;

        /// <summary>By its text, or by the name that an icon button has for screen readers.</summary>
        public IElement GetButton(string text) =>
            part.FindAll("button").Single(button => (button.GetAttribute("aria-label") ?? button.TextContent.Trim()) == text);
    }

    extension(IRenderedComponent<MainLayout> page)
    {
        /// <summary>What the tooltip of a setting is made of.</summary>
        public SettingHelp GetHelp(string label) => page.FindComponents<SettingHelp>()
            .Single(help => help.FindAll($"input[aria-label='{label}']").Count == 1).Instance;

        public Task SetAsync(string label, string value) => page.GetInput(label).ChangeAsync(value);

        public string? GetValue(string label) => page.GetInput(label).GetAttribute("value");

        /// <summary>Chooses how the number of the enemies is set. For a page with one such field.</summary>
        public Task ChooseWayAsync(EnemyWay way)
        {
            var field = page.FindComponents<MudSelect<EnemyWay>>().Single();
            return page.InvokeAsync(() => field.Instance.SelectOption(way));
        }

        /// <summary>Opens the list of the field <i>Preset</i> and waits for its lines.</summary>
        /// <param name="part">The part of the page with the field.</param>
        public void OpenPresets<TPart>(IRenderedComponent<TPart> part)
            where TPart : IComponent
        {
            part.GetInput("Preset").Click();
            page.WaitForElement(".preset-lines button");
        }

        /// <summary>Opens the list of the actors in the player, clicks one and returns the texts of all that were in the list.</summary>
        public string[] ChooseActor(string name)
        {
            page.FindComponent<MudSelect<ActorChoice>>().Find("div.mud-input-control").MouseDown();
            var items = page.WaitForElements(".mud-popover-open .mud-list-item");
            var texts = items.Select(item => item.TextContent.Trim()).ToArray();
            items.Single(item => item.TextContent.Trim() == name).Click();
            return texts;
        }

        public bool HasButton(string text) => page.FindAll("button").Any(button => button.TextContent.Trim() == text);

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
