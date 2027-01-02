using System.Collections.Concurrent;
using System.Net;
using System.Text.Json;
using AiSandBox.Api.Dtos;
using AiSandBox.Decision.Contracts;
using AiSandBox.Simulation.Contracts;
using Microsoft.Extensions.DependencyInjection;

namespace AiSandBox.IntegrationTests;

/// <summary>
/// The trainer and the models of the tests of experiments, in memory. Runs are counted from 1 in the order in which they begin, over
/// restarts of Host too. Everybody always goes up, in a training and with a model, and every stage has one learning and one point.
/// </summary>
internal sealed class ExperimentTrainer : ITrainer, IModelEvaluatorFactory
{
    private const int StartSeed = 5;

    private readonly ConcurrentDictionary<(int Run, int Stage, bool IsEnd), bool> reached = [];
    private int opened;
    private int questions;

    /// <summary>Whether a stage of a run waits at its start. Asked again and again, so a change lets it go on.</summary>
    public Func<int, int, bool> Holds { get; set; } = (_, _) => false;

    /// <summary>The same for the end of a stage, before its model is sent.</summary>
    public Func<int, int, bool> HoldsEnd { get; set; } = (_, _) => false;

    /// <summary>Whether the trainer reports an error at the end of a stage of a run.</summary>
    public Func<int, int, bool> Fails { get; set; } = (_, _) => false;

    /// <summary>A stage that waits does not notice that its run was cancelled, and answers afterwards as if nothing had happened.</summary>
    public bool IsDeaf { get; set; }

    /// <summary>A cancelled run waits all the same, see <see cref="IsDeaf"/>.</summary>
    public bool IsCancelled { get; private set; }

    /// <summary>False: nobody answers at the address of the trainer.</summary>
    public bool IsOn { get; set; } = true;

    /// <summary>Runs before the answer to each question for the status, with the number of the question from 1.</summary>
    public Func<int, Task> OnStatus { get; set; } = _ => Task.CompletedTask;

    public int Opened => Volatile.Read(ref opened);

    /// <summary>A start of an experiment without enemies. Its variants get 1, 2, 3... for the exit.</summary>
    public static StartExperimentDto Create(int variants, string? name = null, int stages = 1) => new()
    {
        Name = name,
        Variants = variants,
        Training = CreateTraining(stages: stages),
        Settings =
        [
            new VaryingSettingDto { Setting = "ExitReward", Numbers = [.. Enumerable.Range(1, variants).Select(number => (decimal?)number)] },
        ],
    };

    /// <summary>Of the hero without enemies.</summary>
    public static StartTrainingDto CreateTraining(string? name = null, int stages = 1) => new()
    {
        Name = name,
        Seed = StartSeed,
        VisionRadius = 3,
        Stages = [.. Enumerable.Repeat(new StartTrainingStageDto { Width = 10, Height = 10, Episodes = 100, MaxTurns = 1 }, stages)],
    };

    /// <summary>Both learn, so that every variant has two models with the radius 3.</summary>
    public static StartExperimentDto CreateJoint(int variants, int stages = 1)
    {
        var experiment = Create(variants, stages: stages);
        return experiment with
        {
            Training = experiment.Training! with
            {
                Learns = "BothAtOnce", Enemies = new EnemySettingsDto { Count = 1, VisionRadius = 3 },
            },
        };
    }

    public Task<SeriesScenario> StartHostAsync(PostgresServer server, CancellationToken cancellationToken) => SeriesScenario.StartAsync(
        server,
        cancellationToken,
        configure: services =>
        {
            services.AddSingleton<ITrainer>(this);
            services.AddSingleton<IModelEvaluatorFactory>(this);
        });

    public static T Read<T>((HttpStatusCode Status, string Text, string? Code) answer, HttpStatusCode expected = HttpStatusCode.Created)
    {
        Assert.AreEqual(expected, answer.Status, answer.Text);
        return JsonSerializer.Deserialize<T>(answer.Text, JsonSerializerOptions.Web)!;
    }

    /// <summary>Starts it and returns it as its page shows it then.</summary>
    public static async Task<ExperimentDto> StartAsync(SeriesScenario scenario, StartExperimentDto experiment, string? key = null)
    {
        var id = Read<ExperimentStartedDto>(await scenario.PostAsync("/experiments", experiment, key)).Id;
        return await GetAsync(scenario, id);
    }

    public static Task<ExperimentDto> GetAsync(SeriesScenario scenario, long id) => scenario.ReadAsync<ExperimentDto>($"/experiments/{id}");

    public static async Task<(HttpStatusCode Status, string Text, string? Code)> SendAsync(
        SeriesScenario scenario, HttpMethod method, string path, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(method, $"/api{path}");
        using var response = await scenario.Host.Client.SendAsync(request, cancellationToken);
        var text = await response.Content.ReadAsStringAsync(cancellationToken);
        return (response.StatusCode, text, response.IsSuccessStatusCode ? null : JsonElement.Parse(text).GetProperty("code").GetString());
    }

    /// <summary>Until this stage of this run has begun. It waits then, if <see cref="Holds"/> says so.</summary>
    public Task WaitForStageAsync(int run, int stage, CancellationToken cancellationToken) =>
        WaitForAsync((run, stage, false), cancellationToken);

    /// <summary>The same for its end and <see cref="HoldsEnd"/>.</summary>
    public Task WaitForEndOfStageAsync(int run, int stage, CancellationToken cancellationToken) =>
        WaitForAsync((run, stage, true), cancellationToken);

    public static Task WaitForStatesAsync(
        SeriesScenario scenario, long experiment, string states, CancellationToken cancellationToken) => SeriesHost.WaitUntilAsync(
        async () =>
        {
            var found = Describe(await GetAsync(scenario, experiment));
            return (found == states, $"Last seen: {found}, expected: {states}");
        },
        cancellationToken);

    /// <summary>As <c>1 Completed, 3 Running</c>.</summary>
    public static string Describe(ExperimentDto experiment) =>
        string.Join(", ", experiment.Variants.Select(variant => $"{variant.Variant} {variant.Training.State}"));

    public async Task<TrainerStatus> GetStatusAsync(CancellationToken cancellationToken)
    {
        await OnStatus(Interlocked.Increment(ref questions));
        return new TrainerStatus(IsReachable: IsOn, IsBusy: false);
    }

    public Task<ITrainerSession> OpenAsync(TrainerStart start, CancellationToken cancellationToken) =>
        Task.FromResult<ITrainerSession>(new Session(this, Interlocked.Increment(ref opened), start.Sides));

    /// <summary>The file has the size of its input.</summary>
    public IModelEvaluator Load(byte[] onnx) =>
        onnx.Length == sizeof(int) ? new Evaluator(BitConverter.ToInt32(onnx)) : throw new ModelUnreadableException("planned");

    private Task WaitForAsync((int Run, int Stage, bool IsEnd) place, CancellationToken cancellationToken) => SeriesHost.WaitUntilAsync(
        () => Task.FromResult((reached.ContainsKey(place), $"Reached: {string.Join(", ", reached.Keys.Order())}")), cancellationToken);

    private async Task HoldAsync((int Run, int Stage, bool IsEnd) place, CancellationToken cancellationToken)
    {
        reached[place] = true;
        while ((place.IsEnd ? HoldsEnd : Holds)(place.Run, place.Stage))
        {
            IsCancelled |= cancellationToken.IsCancellationRequested;
            await Task.Delay(5, IsDeaf ? CancellationToken.None : cancellationToken);
        }
    }

    private sealed class Evaluator(int inputSize) : IModelEvaluator
    {
        public int InputSize => inputSize;

        public void Evaluate(ReadOnlySpan<float> input, Span<float> logits)
        {
            logits.Clear();
            logits[(int)ActorAction.Up - 1] = 1000;
        }

        public void Dispose()
        {
        }
    }

    private sealed class Session(ExperimentTrainer trainer, int run, IReadOnlyList<LearningSide> sides) : ITrainerSession
    {
        private int stage;

        public TrainerStarted Start { get; } = new(new Dictionary<string, string>(), new Dictionary<string, string>());

        public async Task<TrainerActions> StartStageAsync(
            TrainerStage settings, IReadOnlyList<DecidingActor> deciders, CancellationToken cancellationToken)
        {
            stage++;
            await trainer.HoldAsync((run, stage, false), cancellationToken);
            return Choose(deciders);
        }

        public Task<TrainerActions> StepAsync(TrainerStep gameSteps, CancellationToken cancellationToken) =>
            Task.FromResult(Choose(gameSteps.Deciders));

        public async Task<TrainerModels> FinishStageAsync(TrainerStep gameSteps, CancellationToken cancellationToken)
        {
            await trainer.HoldAsync((run, stage, true), cancellationToken);
            return trainer.Fails(run, stage)
                ? throw new TrainerFailedException("planned", "planned")
                : new TrainerModels(
                    sides.ToDictionary(side => side.Side, side => BitConverter.GetBytes(side.InputSize)),
                    sides.ToDictionary(side => side.Side, _ => stage),
                    sides.ToDictionary(side => side.Side, _ => new LearningFigures(256, 0.5, 0.25)));
        }

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;

        private TrainerActions Choose(IReadOnlyList<DecidingActor> deciders) => new(
            [.. deciders.Select(_ => ActorAction.Up)],
            sides.ToDictionary(side => side.Side, _ => stage - 1),
            new Dictionary<ActorSide, LearningFigures>());
    }
}
