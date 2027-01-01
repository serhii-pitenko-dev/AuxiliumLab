using AiSandBox.Api.Dtos;
using AiSandBox.UI.Web.Features.Sandbox.Player;
using Microsoft.Extensions.Time.Testing;

namespace AiSandBox.UI.Web.UnitTests.Features.Sandbox.Player;

/// <summary>
/// Spec 0023, AC-24 and AC-25, with the episode of the criterion: a hero of speed 1 and 11 enemies of speed 10, so 110 steps of
/// others lie between two of its moves. A twelfth enemy never acts, and the ids are not in a row.
/// </summary>
[TestClass]
public sealed class UnevenSpeedsTests : IDisposable
{
    private const int Turns = 150;
    private const int Length = Turns * 111;
    private const int Hero = 4;
    private const int Silent = 12;

    private readonly Source source = new();
    private readonly EpisodePlayer player;

    public UnevenSpeedsTests() => player = new EpisodePlayer(
        source, new EpisodeProgress(Length, new EpisodeEnd(9)), new FakeTimeProvider(), exception => throw exception);

    public required TestContext TestContext { get; init; }

    public void Dispose() => player.Dispose();

    [TestMethod]
    public async Task JournalOfEveryActorIsExactlyItsSteps()
    {
        await player.OpenAsync();
        var ofHero = source.Steps.Where(step => step.Actor == Hero).Select(step => step.Number).ToArray();
        Assert.IsTrue(ofHero.Zip(ofHero.Skip(1)).All(pair => pair.Second - pair.First == 111), "110 steps of others lie between.");
        var choices = ActorChoice.GetList(player.Actors).ToArray();
        Assert.AreEqual("Hero, " + string.Join(", ", Enumerable.Range(1, 12).Select(number => $"Enemy {number}")) + ", All", string.Join(", ", choices));

        foreach (var shown in new[] { 0, 1, 57, Length, 7777 })
        {
            await player.GoToAsync(shown);
            foreach (var choice in choices.SkipLast(1))
            {
                source.Reads.Clear();
                player.Choose(choice);
                var id = GetId(choice);
                int[] expected = [.. source.Steps.Take(shown).Where(step => step.Actor == id).Select(step => step.Number).Reverse()];

                // From the newest to the oldest, as the list does when it is scrolled.
                var lines = new List<int>();
                JournalPage page;
                do
                {
                    page = await player.Journal.GetLinesAsync(lines.Count, 40, TestContext.CancellationToken);
                    lines.AddRange(page.Lines.Select(line => line.Step));
                    Assert.IsLessThanOrEqualTo(ActorSteps.PieceSize * ActorSteps.MaxPieces, player.Journal.KeptSteps);
                }
                while (page.Lines.Count > 0);

                Assert.AreSequenceEqual(expected, lines, $"{choice} at step {shown}");
                Assert.IsLessThanOrEqualTo((expected.Length / 100) + 2, source.Reads.Count, $"{choice} at step {shown}");
            }
        }
    }

    [TestMethod]
    public async Task PanelHasTheFirstLaterMoveWithAtMostOneRead()
    {
        await player.OpenAsync();
        foreach (var shown in new[] { 0, 1, 56, 111, 112, 9000, 9100, Length - 111, Length - 1, Length, 5 })
        {
            await player.GoToAsync(shown);
            foreach (var choice in new[] { ActorChoice.Hero, ActorChoice.Enemy(1), ActorChoice.Enemy(11), ActorChoice.Enemy(Silent) })
            {
                source.Reads.Clear();
                player.Choose(choice);

                var expected = source.Steps.Skip(shown).FirstOrDefault(step => step.Actor == GetId(choice));
                Assert.AreEqual(expected?.Number, player.NextMove.Step?.Number, $"{choice} at step {shown}");
                Assert.AreEqual(expected is null ? NextMoveState.NoMoreMoves : NextMoveState.Known, player.NextMove.State);
                Assert.IsLessThanOrEqualTo(1, source.Reads.Count);
            }
        }
    }

    private static int GetId(ActorChoice choice) => choice.EnemyNumber is { } number ? GetId(number) : Hero;

    private static int GetId(int number) => 10 + (number * number);

    /// <summary>Nobody gets anywhere, so the map is the same after every step.</summary>
    private sealed class Source : IEpisodeSource
    {
        public Source()
        {
            string[] actions = ["up", "down-left", "left", "right"];
            for (var turn = 1; turn <= Turns; turn++)
            {
                foreach (var (actor, speed) in Enumerable.Range(1, 11).Select(number => (GetId(number), 10)).Prepend((Hero, 1)))
                {
                    for (var step = 0; step < speed; step++)
                    {
                        var number = Steps.Count + 1;
                        Steps.Add(new ViewedStepDto(
                            number, turn, actor, new PositionDto(0, 0), actions[number % 4], "blocked", [], [], [],
                            new EnemyViewDto([], SeesWholeMap: false, SeesHero: false), TestEpisode.GetProbabilities(number)));
                    }
                }
            }
        }

        public List<ViewedStepDto> Steps { get; } = [];

        /// <summary>Only those of one actor.</summary>
        public List<string> Reads { get; } = [];

        public Task<PagedListDto<ViewedStepDto>> ReadStepsAsync(int from, int take, CancellationToken cancellationToken) =>
            AnswerAsync(Steps.Skip(from - 1).Take(take));

        public Task<PagedListDto<ViewedStepDto>> ReadActorStepsAsync(
            int actor, int before, int take, CancellationToken cancellationToken)
        {
            Reads.Add($"{actor} before {before}");
            return AnswerAsync(Steps.Where(step => step.Actor == actor && step.Number < before).TakeLast(take));
        }

        public Task<PagedListDto<ViewedStepDto>> ReadNextStepAsync(int actor, int from, CancellationToken cancellationToken)
        {
            Reads.Add($"{actor} from {from}");
            return AnswerAsync(Steps.Where(step => step.Actor == actor && step.Number >= from).Take(1));
        }

        public Task<ViewedMapDto> ReadMapAsync(int step, CancellationToken cancellationToken) => Task.FromResult(new ViewedMapDto(
            20,
            5,
            [
                new MapObjectDto { Id = Hero, Kind = "actor", X = 0, Y = 0 },
                new MapObjectDto { Id = 5, Kind = "exit", X = 19, Y = 4 },
                .. Enumerable.Range(1, Silent).Select(number => new MapObjectDto { Id = GetId(number), Kind = "enemy", X = number, Y = 2 }),
            ],
            [],
            [],
            new EnemyViewDto([], SeesWholeMap: false, SeesHero: false),
            [
                new ViewedActorDto(Hero, ActorSides.Hero, Number: null, HasModel: true),
                .. Enumerable.Range(1, Silent).Select(number => new ViewedActorDto(GetId(number), ActorSides.Enemy, number, HasModel: true)),
            ]));

        public Task<EpisodeProgress> ReadProgressAsync(CancellationToken cancellationToken) =>
            Task.FromResult(new EpisodeProgress(Length, new EpisodeEnd(9)));

        private Task<PagedListDto<ViewedStepDto>> AnswerAsync(IEnumerable<ViewedStepDto> items) =>
            Task.FromResult(new PagedListDto<ViewedStepDto>([.. items], Steps.Count));
    }
}
