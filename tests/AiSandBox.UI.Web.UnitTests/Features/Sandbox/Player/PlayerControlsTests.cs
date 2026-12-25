using AiSandBox.UI.Web.Features.Sandbox.Player;
using AngleSharp.Dom;
using Bunit;

namespace AiSandBox.UI.Web.UnitTests.Features.Sandbox.Player;

/// <summary>Requirement 11 of spec 0005, the fields of the speed and of the pause between turns.</summary>
[TestClass]
public sealed class PlayerControlsTests
{
    private const string Pause = "Pause between turns, s";
    private const string Speed = "Steps per second";

    [TestMethod]
    public async Task ButtonsChangeThePauseByAHalf()
    {
        await using var context = new UiTestContext();
        using var player = Create(context);
        var controls = Render(context, player);
        Assert.AreEqual(TimeSpan.Zero, player.PauseBetweenTurns);

        await PressKeyAsync(controls, isUp: true);
        Assert.AreEqual(TimeSpan.FromSeconds(0.5), player.PauseBetweenTurns);
        await PressKeyAsync(controls, isUp: true);
        await PressKeyAsync(controls, isUp: true);
        Assert.AreEqual(TimeSpan.FromSeconds(1.5), player.PauseBetweenTurns);
        await PressKeyAsync(controls, isUp: false);
        Assert.AreEqual(TimeSpan.FromSeconds(1), player.PauseBetweenTurns);
        Assert.AreEqual("1.0", GetInput(controls, Pause).GetAttribute("value"));
    }

    [TestMethod]
    [DataRow("-0.5", "Must be 0 to 10.")]
    [DataRow("10.1", "Must be 0 to 10.")]
    [DataRow("0.25", "Must have at most 1 decimal.")]
    [DataRow("1,5", "Not a valid number")]
    [DataRow("", "Must be 0 to 10.")]
    public async Task WrongPauseIsShownAndNotGivenToThePlayer(string text, string error)
    {
        await using var context = new UiTestContext();
        using var player = Create(context);
        var controls = Render(context, player);
        await GetInput(controls, Pause).InputAsync("2.5");
        Assert.AreEqual(TimeSpan.FromSeconds(2.5), player.PauseBetweenTurns);
        Assert.AreNotEqual("true", GetInput(controls, Pause).GetAttribute("aria-invalid"));

        await GetInput(controls, Pause).InputAsync(text);

        controls.WaitForAssertion(() => Assert.AreEqual("true", GetInput(controls, Pause).GetAttribute("aria-invalid")));
        Assert.Contains(error, controls.Markup);
        Assert.AreEqual(TimeSpan.FromSeconds(2.5), player.PauseBetweenTurns);

        await GetInput(controls, Pause).InputAsync("10");
        Assert.AreEqual(TimeSpan.FromSeconds(10), player.PauseBetweenTurns);
    }

    [TestMethod]
    public async Task AnotherEpisodeHasTheSameSpeedAndPause()
    {
        await using var context = new UiTestContext();
        using var first = Create(context);
        using var second = Create(context);
        var controls = Render(context, first);
        await GetInput(controls, Speed).InputAsync("20");
        await GetInput(controls, Pause).InputAsync("1.5");

        controls.Render(parameters => parameters.Add(part => part.Player, second));

        Assert.AreEqual(20, second.StepsPerSecond);
        Assert.AreEqual(TimeSpan.FromSeconds(1.5), second.PauseBetweenTurns);
        Assert.AreEqual("1.5", GetInput(controls, Pause).GetAttribute("value"));
    }

    /// <summary>For example Run after Cancel, or another recording from the list.</summary>
    [TestMethod]
    public async Task PlayerAfterATimeWithoutOneHasTheSameSpeedAndPause()
    {
        await using var context = new UiTestContext();
        using var first = Create(context);
        using var second = Create(context);
        var pace = new PlayerPace();
        var controls = Render(context, first, pace);
        await GetInput(controls, Speed).InputAsync("20");
        await GetInput(controls, Pause).InputAsync("1.5");
        await controls.Find("input[type=checkbox]").ChangeAsync(true);
        // The last right value counts.
        await GetInput(controls, Speed).InputAsync("99");
        await context.DisposeComponentsAsync();

        controls = Render(context, second, pace);

        Assert.IsNull(second.StepsPerSecond);
        Assert.AreEqual(TimeSpan.FromSeconds(1.5), second.PauseBetweenTurns);
        Assert.AreEqual("1.5", GetInput(controls, Pause).GetAttribute("value"));
        await controls.Find("input[type=checkbox]").ChangeAsync(false);
        Assert.AreEqual(20, second.StepsPerSecond);
        Assert.AreEqual("20", GetInput(controls, Speed).GetAttribute("value"));
    }

    [TestMethod]
    public async Task ControlsThatAreGoneDoNotListenToThePace()
    {
        await using var context = new UiTestContext();
        using var player = Create(context);
        var pace = new PlayerPace();
        Render(context, player, pace);
        pace.StepsPerSecond = 20;
        Assert.AreEqual(20, player.StepsPerSecond);

        await context.DisposeComponentsAsync();
        pace.StepsPerSecond = 30;

        Assert.AreEqual(20, player.StepsPerSecond);
    }

    /// <summary>It has no effect then.</summary>
    [TestMethod]
    public async Task PauseCannotBeChangedWithAsFastAsPossible()
    {
        await using var context = new UiTestContext();
        using var player = Create(context);
        var controls = Render(context, player);

        await controls.Find("input[type=checkbox]").ChangeAsync(true);

        Assert.IsNull(player.StepsPerSecond);
        Assert.IsTrue(GetInput(controls, Pause).IsDisabled());
        Assert.IsTrue(GetInput(controls, Speed).IsDisabled());
    }

    private static EpisodePlayer Create(UiTestContext context)
    {
        var source = new FakeEpisodeSource(new TestEpisode(40));
        return new EpisodePlayer(
            source, new EpisodeProgress(40, source.End), context.Clock, exception => throw exception);
    }

    private static IRenderedComponent<PlayerControls> Render(
        UiTestContext context, EpisodePlayer player, PlayerPace? pace = null) =>
        context.Render<PlayerControls>(parameters => parameters
            .Add(part => part.Player, player)
            .Add(part => part.Pace, pace ?? new PlayerPace())
            .Add(part => part.View, new PlayerView()));

    private static IElement GetInput(IRenderedComponent<PlayerControls> controls, string label) =>
        controls.Find($"#{controls.FindAll("label").First(item => item.TextContent.Trim() == label).GetAttribute("for")}");

    /// <summary>The arrow keys do the same as the small buttons of the field.</summary>
    private static Task PressKeyAsync(IRenderedComponent<PlayerControls> controls, bool isUp)
    {
        var field = controls.FindComponent<MudBlazor.MudNumericField<decimal?>>().Instance;
        return controls.InvokeAsync(isUp ? field.Increment : field.Decrement);
    }
}
