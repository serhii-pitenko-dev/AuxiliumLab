using System.Collections.Concurrent;
using System.Globalization;
using AiSandBox.Api.Dtos;
using AiSandBox.SharedKernel;
using AiSandBox.UI.Web.Api;
using AiSandBox.UI.Web.Features.Sandbox.Player;
using Microsoft.Extensions.Time.Testing;

namespace AiSandBox.UI.Web.UnitTests.Features.Sandbox.Player;

/// <summary>
/// AC-17 of spec 0005 with random sequences of playing, stepping and jumping, while the answers take different times and come
/// in any order. What must be shown is calculated here from the cells of the episode, not with code of the UI.
/// </summary>
[TestClass]
public sealed class EpisodePlayerRandomTests
{
    private const int Total = 5000;
    private const int MostSteps = 1000;

    /// <summary>The slowest answer.</summary>
    private const int LongestAnswer = 400;

    [TestMethod]
    [DataRow(1, false)]
    [DataRow(2, false)]
    [DataRow(3, false)]
    [DataRow(4, false)]
    [DataRow(5, false)]
    [DataRow(6, false)]
    [DataRow(7, true)]
    [DataRow(8, true)]
    [DataRow(9, true)]
    [DataRow(10, true)]
    [DataRow(11, true)]
    [DataRow(12, true)]
    public void EveryWayShowsTheSameAndKeepsFewSteps(int seed, bool isLive)
    {
        using var run = new Run(seed, isLive);
        for (var action = 0; action < 250; action++)
        {
            run.DoSomething();
        }

        run.PlayToTheEnd();
    }

    /// <summary>The numbers of AC-19: the answer for 201 to 300 comes after the jump to 550.</summary>
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void AnswerForTheStepsBeforeAJumpIsDropped(bool lateAnswerFirst)
    {
        var episode = new TestEpisode(1000);
        var clock = new FakeTimeProvider(TestData.Now);
        var source = new FakeEpisodeSource(episode);
        using var player = new EpisodePlayer(source, new EpisodeProgress(1000, source.End), clock, fault => throw fault);
        _ = player.OpenAsync();
        player.StepsPerSecond = 10;
        player.Play();
        Advance(18_050);
        source.HoldsBack = true;
        Advance(1_000);
        Assert.AreEqual("steps 201 100", source.Calls[^1]);

        var jump = player.GoToAsync(550);
        source.Answer(lateAnswerFirst
            ? ["steps 201 100", "map 550", "steps 520 100"]
            : ["map 550", "steps 520 100", "steps 201 100"]);
        Assert.IsTrue(jump.IsCompletedSuccessfully);
        Assert.AreEqual(550, player.Shown);
        Advance(5_000);

        Assert.IsInRange(599, 600, player.Shown);
        Assert.AreEqual(episode.GetCellAfter(player.Shown), player.Map!.Actors.Single().Cell);
        Assert.AreEqual("steps 620 100", source.Calls[^1]);
        Assert.IsNull(player.Find(300));

        void Advance(int milliseconds)
        {
            for (; milliseconds > 0; milliseconds--)
            {
                clock.Advance(TimeSpan.FromMilliseconds(1));
            }
        }
    }

    /// <summary>One player with its episode, its clock and what must be true about it at every moment.</summary>
    private sealed class Run : IDisposable
    {
        private readonly Random random;
        private readonly TestEpisode episode = new(Total, speed: 10);
        private readonly FakeTimeProvider clock = new(TestData.Now);
        private readonly BrowserThread thread = new();
        private readonly SlowSource source;
        private readonly EpisodePlayer player;
        private readonly List<Task> running = [];
        private int journalRequests;

        public Run(int seed, bool isLive)
        {
            SynchronizationContext.SetSynchronizationContext(thread);
            random = new Random(seed);
            source = new SlowSource(episode, clock, random, isLive);
            player = new EpisodePlayer(
                source, new EpisodeProgress(source.Played, source.End), clock, fault => throw new AssertFailedException($"{fault}"));
            player.Changed += Check;
            running.Add(player.OpenAsync());
            Settle();
            Assert.IsNotNull(player.Map);
        }

        public void DoSomething()
        {
            switch (random.Next(8))
            {
                case 0:
                    // Near what is shown, near the borders of what is kept, or anywhere.
                    var target = random.Next(4) switch
                    {
                        0 => player.Shown + random.Next(-60, 61),
                        1 => player.Shown + MostSteps + random.Next(-40, 41),
                        2 => player.Shown - MostSteps + random.Next(-40, 41),
                        _ => random.Next(Total + 1),
                    };
                    var step = Math.Clamp(target, 0, player.Progress.Steps);
                    running.Add(player.GoToAsync(step));
                    if (!player.IsPlaying && random.Next(2) == 0)
                    {
                        Settle();
                        Assert.AreEqual(step, player.Shown);
                    }

                    break;
                case 1:
                    MoveMany(player.StepBackAsync, -1);
                    break;
                case 2:
                    MoveMany(player.StepForwardAsync, 1);
                    break;
                case 3:
                    player.StepsPerSecond = random.Next(3) switch { 0 => null, 1 => 50, _ => random.Next(1, 51) };
                    break;
                case 4 or 5:
                    player.Play();
                    Advance(random.Next(1500));
                    break;
                case 6:
                    player.Pause();
                    break;
                default:
                    running.Add(CheckJournalAsync(random.Next(player.Shown + 1), random.Next(1, 60)));
                    Advance(random.Next(300));
                    break;
            }

            Check();
        }

        public void PlayToTheEnd()
        {
            player.StepsPerSecond = null;
            player.Play();
            for (var second = 0; second < 60 && !player.IsAtEnd; second++)
            {
                Advance(1000);
            }

            Settle();
            Assert.AreEqual(Total, player.Shown);
            Assert.IsFalse(player.IsPlaying);

            // The whole journal, as the user scrolls.
            for (var start = 0; start < Total; start += 45)
            {
                var lines = CheckJournalAsync(start, 50);
                Settle();
                Assert.IsTrue(lines.IsCompletedSuccessfully);
            }

            // Also without a hurry: back over the border of what is kept.
            for (var back = 0; back < 1100; back++)
            {
                running.Add(player.StepBackAsync());
                Advance(3);
            }

            Settle();
            Assert.AreEqual(Total - 1100, player.Shown);
        }

        public void Dispose()
        {
            player.Dispose();
            SynchronizationContext.SetSynchronizationContext(null);
        }

        /// <summary>Presses a button many times, faster than the answers come.</summary>
        private void MoveMany(Func<Task> move, int direction)
        {
            var expected = player.Target ?? player.Shown;
            var count = random.Next(1, 160);
            var pause = random.Next(4);
            for (var press = 0; press < count; press++)
            {
                // A live run grows meanwhile.
                expected = direction < 0
                    ? Math.Max(0, expected - 1)
                    : Math.Max(expected, Math.Min(player.Progress.Steps, expected + 1));
                running.Add(move());
                Advance(pause);
            }

            Settle();
            Assert.AreEqual(expected, player.Shown);
        }

        /// <summary>
        /// Lets everything end that is running. While the player plays, the reads for playing go on, but no jump is left.
        /// </summary>
        private void Settle()
        {
            Advance((2 * LongestAnswer) + 1100);
            Assert.IsNull(player.Target);
            foreach (var task in running)
            {
                Assert.IsTrue(task.IsCompletedSuccessfully, $"{task.Status} {task.Exception}");
            }

            running.Clear();
        }

        private void Advance(int milliseconds)
        {
            for (; milliseconds > 0; milliseconds--)
            {
                clock.Advance(TimeSpan.FromMilliseconds(1));
                thread.RunPosted();
            }
        }

        private void Check()
        {
            Assert.IsNull(player.Failure, $"{player.Failure}");
            Assert.IsLessThanOrEqualTo(MostSteps, player.KeptSteps);
            Assert.IsLessThanOrEqualTo(MostSteps, player.Journal.KeptSteps);
            if (player.Map is not { } map)
            {
                return;
            }

            var step = player.Shown;
            var cell = episode.GetCellAfter(step);
            Assert.AreEqual((1, "actor", cell), map.Actors.Select(item => (item.Id, item.Kind, item.Cell)).Single());
            Assert.AreEqual((TestEpisode.Width, TestEpisode.Height), (map.Width, map.Height));
            Assert.AreSequenceEqual(
                [(3, "block", new PositionDto(2, 2)), (2, "exit", new PositionDto(5, 4))],
                map.Things.Select(item => (item.Id, item.Kind, item.Cell)));
            Assert.AreEqual(GetTrail(step), Describe(player.Trail), $"Step {step}");
            Assert.AreEqual(step, player.Journal.Count);
            Assert.AreEqual(
                source.End is not null && player.Progress.End is not null && step == Total ? "Stopped after 5,000 steps" : null,
                player.Journal.End);
        }

        /// <summary>
        /// The list drops an answer after which it has asked again: because it was scrolled or because of another shown step.
        /// Then a line can be missing, but it is never wrong.
        /// </summary>
        private async Task CheckJournalAsync(int start, int count)
        {
            var request = ++journalRequests;
            var shown = player.Shown;
            var newest = shown - start;
            var lines = await player.Journal.GetLinesAsync(start, count, CancellationToken.None);

            var expected = new List<(int, string)>();
            for (var number = newest; number > 0 && number > newest - count; number--)
            {
                expected.Add((number, GetLine(number)));
            }

            var isCurrent = request == journalRequests && shown == player.Shown;
            Assert.AreSequenceEqual(
                expected,
                lines.Select((line, index) => !isCurrent && line.Text == $"Step {line.Step}: not available"
                    ? expected[index]
                    : (line.Step, line.Text)));
        }

        private string GetLine(int number)
        {
            var step = episode.Steps[number - 1];
            var (from, to) = (episode.GetCellAfter(number - 1), episode.GetCellAfter(number));
            var action = step switch
            {
                { Action: "stay" } => "stay, turn ended",
                _ when from == to => $"{step.Action}, blocked at ({from.X},{from.Y})",
                _ => $"{step.Action} ({from.X},{from.Y}) → ({to.X},{to.Y})",
            };
            return string.Create(CultureInfo.InvariantCulture, $"Step {number:N0} · Turn {step.Turn:N0} · Actor 1: {action}");
        }

        /// <summary>The cells of the turn of this step up to it, the sides with a mark and the dot.</summary>
        private string GetTrail(int step)
        {
            if (step == 0)
            {
                return "||";
            }

            var first = step;
            while (first > 1 && episode.Steps[first - 2].Turn == episode.Steps[step - 1].Turn)
            {
                first--;
            }

            var cells = new List<PositionDto> { episode.GetCellAfter(first - 1) };
            var (marks, dot) = ("", "");
            for (var number = first; number <= step; number++)
            {
                var (action, cell) = (episode.Steps[number - 1].Action, episode.GetCellAfter(number));
                if (action == "stay")
                {
                    dot = $"{cell}";
                }
                else if (cell == cells[^1])
                {
                    marks += $"{cell} {action};";
                }
                else
                {
                    cells.Add(cell);
                }
            }

            return $"{string.Concat(cells)}|{marks}|{dot}";
        }

        private static string Describe(Trail trail) =>
            $"{string.Concat(trail.Cells)}|{string.Concat(trail.Bumps.Select(bump => $"{bump.Cell} {bump.Direction};"))}|{trail.Stay}";
    }

    /// <summary>
    /// Everything runs on the thread of the test, as in the browser. Without it a wait that several others share goes on in the
    /// thread pool.
    /// </summary>
    private sealed class BrowserThread : SynchronizationContext
    {
        private readonly ConcurrentQueue<(SendOrPostCallback Work, object? State)> posted = [];

        public override void Post(SendOrPostCallback d, object? state) => posted.Enqueue((d, state));

        public void RunPosted()
        {
            while (posted.TryDequeue(out var item))
            {
                item.Work(item.State);
            }
        }
    }

    /// <summary>
    /// Every answer takes its own time and does not obey the token. Its content is as old as its question. A live run is
    /// played while the user watches.
    /// </summary>
    private sealed class SlowSource(TestEpisode episode, FakeTimeProvider clock, Random random, bool isLive) : IEpisodeSource
    {
        private readonly DateTimeOffset begin = clock.GetUtcNow();

        /// <summary>A live run gets a step every 40 ms; the end is known a little later than the last step.</summary>
        public int Played => isLive ? (int)Math.Min(Total, Age.TotalMilliseconds / 40) : Total;

        public EpisodeEnd? End => !isLive || Age > TimeSpan.FromMilliseconds((40 * Total) + 100) ? new EpisodeEnd(9) : null;

        private TimeSpan Age => clock.GetUtcNow() - begin;

        public Task<PagedListDto<ViewedStepDto>> ReadStepsAsync(int from, int take, CancellationToken cancellationToken)
        {
            Assert.IsGreaterThan(0, from);
            Assert.IsInRange(1, 100, take);
            return AnswerAsync(episode.GetSteps(from, take, Played));
        }

        public Task<MapDto> ReadMapAsync(int step, CancellationToken cancellationToken) =>
            step <= Played
                ? AnswerAsync(episode.GetMap(step))
                : throw new ApiException(ErrorCodes.StepNotPlayed, 404);

        public Task<EpisodeProgress> ReadProgressAsync(CancellationToken cancellationToken) =>
            AnswerAsync(new EpisodeProgress(Played, End));

        private async Task<T> AnswerAsync<T>(T answer)
        {
            var wait = random.Next(3) == 0 ? 0 : random.Next(LongestAnswer);
            if (wait > 0)
            {
                await Task.Delay(TimeSpan.FromMilliseconds(wait), clock, CancellationToken.None);
            }

            return answer;
        }
    }
}
