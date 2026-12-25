using AiSandBox.Api.Dtos;
using AiSandBox.UI.Web.Features.Sandbox.Recordings;

namespace AiSandBox.UI.Web.UnitTests.Features.Sandbox.Recordings;

/// <summary>Requirement 13 of spec 0005: the neighbours over the pages while the series runs.</summary>
[TestClass]
public sealed class RecordingPagesTests
{
    private const int Episodes = 300;

    /// <summary>An episode in the list has at most as many earlier ones without a result as there are other threads.</summary>
    private const int OtherThreads = 23;

    /// <summary>Recordings are added before and between the reads. The search has to end when no more can come.</summary>
    [TestMethod]
    [DataRow(1)]
    [DataRow(-1)]
    public async Task NeighbourIsTheRightOneWhileRecordingsAreAdded(int direction)
    {
        for (var seed = 0; seed < 1000; seed++)
        {
            var random = new Random(seed);
            var numbers = Enumerable.Range(1, Episodes).ToArray();
            random.Shuffle(numbers);
            var recorded = new SortedSet<int>(numbers.Take(random.Next(21, 150)));
            var isRunning = false;
            var reads = 0;

            // The last one of a page for the next, the first one for the previous: the neighbour is on another page.
            var firstOfPage = 20 * random.Next(1, ((recorded.Count - 1) / 20) + 1);
            var episode = recorded.ElementAt(direction > 0 ? firstOfPage - 1 : firstOfPage);
            var missing = numbers.Except(recorded).ToList();
            var earlier = new Queue<int>(missing.Where(number => number < episode).Take(OtherThreads));
            var later = new Queue<int>(missing.Where(number => number > episode));
            var pages = new RecordingPages((skip, take, _) =>
            {
                if (isRunning)
                {
                    reads++;
                    Assert.IsLessThanOrEqualTo(1000, reads, $"The search does not end, seed {seed}.");
                    Record();
                }

                return Task.FromResult(CreateList(recorded, skip, take));
            });
            pages.Show(await pages.ReadPageOfAsync(episode, CancellationToken.None));
            Assert.IsNull(pages.FindNeighbour(episode, direction));
            Record();
            isRunning = true;

            pages.Show(await pages.ReadNeighbourAsync(episode, direction, CancellationToken.None));

            var expected = direction > 0
                ? recorded.First(number => number > episode)
                : recorded.Last(number => number < episode);
            Assert.AreEqual(expected, pages.FindNeighbour(episode, direction)?.Episode, $"Seed {seed}, episode {episode}.");

            void Record()
            {
                Move(earlier, random.Next(4) == 0 ? OtherThreads : random.Next(3));
                Move(later, random.Next(4));
            }

            void Move(Queue<int> from, int most)
            {
                for (var count = random.Next(most + 1); count > 0 && from.TryDequeue(out var number); count--)
                {
                    recorded.Add(number);
                }
            }
        }
    }

    private static RecordingListDto CreateList(SortedSet<int> recorded, int skip, int take) => new()
    {
        Items = [.. recorded.Skip(skip).Take(take).Select(number => new RecordingSummaryDto
        {
            Episode = number,
            Outcome = "ExitReached",
            CaughtBy = null,
            Turns = 20,
            Steps = 40,
            AllSteps = 40,
            BlockedSteps = 3,
            ShortestPath = 7,
            Seed = 5,
            Saved = TestData.Now,
        })],
        Total = recorded.Count,
        Maximum = Episodes,
        Matching = Episodes,
    };
}
