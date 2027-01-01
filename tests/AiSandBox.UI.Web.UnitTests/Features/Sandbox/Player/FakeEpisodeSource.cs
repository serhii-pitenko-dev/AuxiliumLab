using AiSandBox.Api.Dtos;
using AiSandBox.UI.Web.Api;
using AiSandBox.UI.Web.Features.Sandbox.Player;

namespace AiSandBox.UI.Web.UnitTests.Features.Sandbox.Player;

/// <summary>Answers at once, unless the test holds the answers back. It does not obey the tokens, like a late answer.</summary>
internal sealed class FakeEpisodeSource(TestEpisode episode) : IEpisodeSource
{
    private readonly List<(string Call, Action Answer)> held = [];

    /// <summary>
    /// For example <c>steps 101 100</c>, <c>map 550</c>, <c>progress</c>, and <see cref="TestEpisode.GetCall"/>.
    /// </summary>
    public List<string> Calls { get; } = [];

    /// <summary>The steps that Host has played.</summary>
    public int Played { get; set; } = episode.Steps.Count;

    /// <summary>Null while Host plays.</summary>
    public EpisodeEnd? End { get; set; } = new(1, "ExitReached");

    /// <summary>Null: the map after the step.</summary>
    public Func<int, ViewedMapDto>? Map { get; set; }

    public bool HoldsBack { get; set; }

    /// <summary>Why no more steps are given.</summary>
    public ApiException? StepsRefusal { get; set; }

    public Task<PagedListDto<ViewedStepDto>> ReadStepsAsync(int from, int take, CancellationToken cancellationToken) =>
        AnswerAsync($"steps {from} {take}", () => StepsRefusal is null ? episode.GetSteps(from, take, Played) : throw StepsRefusal);

    public Task<PagedListDto<ViewedStepDto>> ReadActorStepsAsync(
        int actor, int before, int take, CancellationToken cancellationToken) =>
        AnswerOfActorAsync(new StepRangeDto { Actor = $"{actor}", Before = before, Take = take });

    public Task<PagedListDto<ViewedStepDto>> ReadNextStepAsync(int actor, int from, CancellationToken cancellationToken) =>
        AnswerOfActorAsync(new StepRangeDto { Actor = $"{actor}", From = from, Take = 1 });

    public Task<ViewedMapDto> ReadMapAsync(int step, CancellationToken cancellationToken) =>
        AnswerAsync($"map {step}", () => Map is null ? episode.GetMap(step) : Map(step));

    public Task<EpisodeProgress> ReadProgressAsync(CancellationToken cancellationToken) =>
        AnswerAsync("progress", () => new EpisodeProgress(Played, End));

    /// <summary>Gives the answers of the calls that are held back, in this order, and forgets them.</summary>
    public void Answer(params string[] calls)
    {
        foreach (var call in calls)
        {
            var index = held.FindIndex(item => item.Call == call);
            var answer = held[index].Answer;
            held.RemoveAt(index);
            answer();
        }
    }

    private Task<PagedListDto<ViewedStepDto>> AnswerOfActorAsync(StepRangeDto range) =>
        AnswerAsync(
            TestEpisode.GetCall(range),
            () => StepsRefusal is null ? episode.GetActorSteps(range, Played) : throw StepsRefusal);

    private Task<T> AnswerAsync<T>(string call, Func<T> getAnswer)
    {
        Calls.Add(call);
        var answer = new TaskCompletionSource<T>();
        void Complete()
        {
            try
            {
                answer.SetResult(getAnswer());
            }
            catch (Exception exception) when (exception is not InvalidOperationException)
            {
                answer.SetException(exception);
            }
        }

        if (HoldsBack)
        {
            held.Add((call, Complete));
        }
        else
        {
            Complete();
        }

        return answer.Task;
    }
}
