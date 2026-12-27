using Aisandbox.Training.V1;

namespace AiSandBox.Heavy.IntegrationTests;

/// <summary>
/// When which of two sides has to learn, from the text of spec 0014 (requirements 15, 18 and 19). In turns every decision has the
/// number of the phase in which it was made, and is learned from only when it is completed in the same one. At the same time
/// each side has a count of its own and learns from everything that it completes.
/// </summary>
/// <param name="learningsPerPhase">0: both learn at the same time.</param>
internal sealed class LearningsBySpec(int learningsPerPhase)
{
    private const int Enough = 8192;
    private const int EnoughAtTheEnd = 256;

    /// <summary>By game and actor.</summary>
    private readonly Dictionary<(int Game, int Actor), (bool IsHero, int Phase)> pending = [];

    private int keptOfHero;
    private int keptOfEnemies;

    public (int Hero, int Enemies) Learnings { get; private set; }

    /// <summary>From 0. The count of the learnings goes on over the stages. Always 0 when both learn at the same time.</summary>
    public int Phase => learningsPerPhase == 0 ? 0 : (Learnings.Hero + Learnings.Enemies) / learningsPerPhase;

    /// <summary>Of every message after which somebody learned: the side and the number of decisions.</summary>
    public List<string> Log { get; } = [];

    /// <summary>Of the last message.</summary>
    public IReadOnlyList<(bool IsHero, int Decisions)> Latest { get; private set; } = [];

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
        (keptOfHero, keptOfEnemies) = (0, 0);
        Log.Add("stage");
        Ask(deciders);
    }

    public void Play(IEnumerable<(int Game, int Actor)> completed, IEnumerable<ExpectedDecider> deciders, bool isLast)
    {
        foreach (var actor in completed)
        {
            Assert.IsTrue(pending.Remove(actor, out var decision));
            if (learningsPerPhase > 0 && decision != (Phase % 2 == 0, Phase))
            {
                continue;
            }

            keptOfHero += decision.IsHero ? 1 : 0;
            keptOfEnemies += decision.IsHero ? 0 : 1;
        }

        // In turns the other side has nothing here, so at most one of them learns.
        var enough = isLast ? EnoughAtTheEnd : Enough;
        var learned = new List<string>();
        var latest = new List<(bool, int)>();
        if (keptOfHero >= enough)
        {
            learned.Add($"hero {keptOfHero}");
            latest.Add((true, keptOfHero));
            keptOfHero = 0;
            Learnings = (Learnings.Hero + 1, Learnings.Enemies);
        }

        if (keptOfEnemies >= enough)
        {
            learned.Add($"enemies {keptOfEnemies}");
            latest.Add((false, keptOfEnemies));
            keptOfEnemies = 0;
            Learnings = (Learnings.Hero, Learnings.Enemies + 1);
        }

        Latest = latest;
        if (learned.Count > 0)
        {
            Log.Add(string.Join(" + ", learned));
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
