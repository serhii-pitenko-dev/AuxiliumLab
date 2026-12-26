using Aisandbox.Training.V1;

namespace AiSandBox.IntegrationTests;

/// <summary>
/// When which side has to learn while they take turns, from the text of spec 0014 (requirements 15, 18 and 19): every decision
/// has the number of the phase in which it was made, and is learned from only when it is completed in the same one.
/// </summary>
internal sealed class PhasesBySpec(int learningsPerPhase)
{
    private const int Enough = 8192;
    private const int EnoughAtTheEnd = 256;

    /// <summary>By game and actor.</summary>
    private readonly Dictionary<(int Game, int Actor), (bool IsHero, int Phase)> pending = [];

    private int kept;

    public (int Hero, int Enemies) Learnings { get; private set; }

    /// <summary>From 0. The count of the learnings goes on over the stages.</summary>
    public int Phase => (Learnings.Hero + Learnings.Enemies) / learningsPerPhase;

    /// <summary>Of every learning: the side and the number of decisions.</summary>
    public List<string> Log { get; } = [];

    public void Receive(HostMessage message)
    {
        if (message.StartStage is { } stage)
        {
            StartStage(ToExpected(stage.Deciders));
        }
        else
        {
            var step = message.Step;
            Play(step.Completed.Select(item => (item.Game, item.Actor)), ToExpected(step.Deciders), step.FinishStage);
        }

        static IEnumerable<ExpectedDecider> ToExpected(IEnumerable<Decider> deciders) =>
            deciders.Select(item => new ExpectedDecider(item.Game, item.Actor, item.Side == Side.Hero, []));
    }

    public void StartStage(IEnumerable<ExpectedDecider> deciders)
    {
        pending.Clear();
        kept = 0;
        Log.Add("stage");
        Ask(deciders);
    }

    public void Play(IEnumerable<(int Game, int Actor)> completed, IEnumerable<ExpectedDecider> deciders, bool isLast)
    {
        var heroLearns = Phase % 2 == 0;
        foreach (var actor in completed)
        {
            Assert.IsTrue(pending.Remove(actor, out var decision));
            kept += decision == (heroLearns, Phase) ? 1 : 0;
        }

        if (kept >= (isLast ? EnoughAtTheEnd : Enough))
        {
            Log.Add($"{(heroLearns ? "hero" : "enemies")} {kept}");
            kept = 0;
            Learnings = heroLearns ? (Learnings.Hero + 1, Learnings.Enemies) : (Learnings.Hero, Learnings.Enemies + 1);
        }

        if (!isLast)
        {
            Ask(deciders);
        }
    }

    private void Ask(IEnumerable<ExpectedDecider> deciders)
    {
        foreach (var decider in deciders)
        {
            pending.Add((decider.Game, decider.Actor), (decider.IsHero, Phase));
        }
    }
}
