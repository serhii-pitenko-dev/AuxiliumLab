using AiSandBox.Simulation.Application;
using AiSandBox.Simulation.Application.Commands.StartExperiment;
using AiSandBox.Simulation.Application.Queries.GetExperiment;
using AiSandBox.Simulation.Application.Queries.ListExperiments;
using AiSandBox.Simulation.Contracts;
using AiSandBox.Simulation.Domain;

namespace AiSandBox.Simulation.UnitTests;

/// <summary>The experiments. They never change, so they are not copied.</summary>
internal sealed partial class InMemorySeriesStore : IStartedExperimentReader, IGetExperimentReader, IListExperimentsReader
{
    private readonly Dictionary<long, Experiment> experiments = [];
    private long lastExperimentId;

    public Experiment? FindExperiment(long id)
    {
        lock (gate)
        {
            return experiments.GetValueOrDefault(id);
        }
    }

    /// <summary>Copies of the saved trainings of an experiment, in the order of the variants.</summary>
    public IReadOnlyList<Training> GetVariants(long experimentId)
    {
        lock (gate)
        {
            return
            [
                .. trainings.Values.Where(training => training.ExperimentId == experimentId)
                    .OrderBy(training => training.Variant).Select(CopyTraining),
            ];
        }
    }

    /// <summary>The next experiment gets the id after this one.</summary>
    public void SetLastExperimentId(long id) => Interlocked.Exchange(ref lastExperimentId, id);

    /// <summary>As after a choice of the worker that was given up and committed late: saved as running, but nothing runs.</summary>
    public void StartWithoutRun(long trainingId)
    {
        lock (gate)
        {
            trainings[trainingId].Start(default);
        }
    }

    Task<StartedExperiment?> IStartedExperimentReader.FindStartedAsync(
        string requestKey, CancellationToken cancellationToken)
    {
        CheckAvailable();
        return Task.FromResult(FindStartedExperiment(requestKey));
    }

    Task<SavedExperiment?> IGetExperimentReader.FindAsync(long id, CancellationToken cancellationToken)
    {
        CheckAvailable();
        lock (gate)
        {
            return Task.FromResult(experiments.GetValueOrDefault(id) is { } found
                ? new SavedExperiment(
                    found.Id,
                    found.Name,
                    found.VariantCount,
                    found.VaryingSettings,
                    found.Created,
                    [
                        .. trainings.Values.Where(training => training.ExperimentId == id)
                            .OrderBy(training => training.Variant).Select(ToSavedTraining),
                    ])
                : null);
        }
    }

    Task<ExperimentList> IListExperimentsReader.ListAsync(int skip, int take, CancellationToken cancellationToken)
    {
        CheckAvailable();
        lock (gate)
        {
            return Task.FromResult(new ExperimentList(
                [
                    .. experiments.Values
                        .OrderByDescending(item => item.Created).ThenByDescending(item => item.Id).Skip(skip).Take(take)
                        .Select(item => new ExperimentSummary(
                            item.Id,
                            item.Name,
                            item.VaryingSettings,
                            item.Created,
                            new ExperimentStatus(
                                item.VariantCount,
                                Count(item.Id, TrainingState.Queued),
                                Count(item.Id, TrainingState.Running),
                                Count(item.Id, TrainingState.Completed),
                                Count(item.Id, TrainingState.Failed)))),
                ],
                experiments.Count));
        }

        int Count(long id, TrainingState state) =>
            trainings.Values.Count(training => training.ExperimentId == id && training.State == state);
    }

    private StartedExperiment? FindStartedExperiment(string requestKey)
    {
        lock (gate)
        {
            return experiments.Values.SingleOrDefault(item => item.RequestKey == requestKey) is { } found
                ? new StartedExperiment(found.Id, found.Name, GetVariants(found.Id)[0].Seed, false)
                : null;
        }
    }

    private sealed partial class UnitOfWork
    {
        private readonly List<Experiment> addedExperiments = [];
        private readonly List<Experiment> removedExperiments = [];

        public Task<StartedExperiment?> FindStartedExperimentAsync(string requestKey, CancellationToken cancellationToken)
        {
            store.CheckAvailable();
            return Task.FromResult(store.FindStartedExperiment(requestKey));
        }

        public Task<bool> IsNameTakenAsync(Experiment experiment, CancellationToken cancellationToken)
        {
            store.CheckAvailable();
            lock (store.gate)
            {
                return Task.FromResult(HasOtherWithName(experiment));
            }
        }

        public Task<string?> FindNameOfTrainingAsync(IReadOnlyList<string> names, CancellationToken cancellationToken)
        {
            store.CheckAvailable();
            lock (store.gate)
            {
                return Task.FromResult(names.FirstOrDefault(
                    name => store.trainings.Values.Any(training => training.NormalizedName == UserGivenName.Normalize(name))));
            }
        }

        public Task<long> GetNextExperimentIdAsync(CancellationToken cancellationToken)
        {
            store.CheckAvailable();
            return Task.FromResult(Interlocked.Increment(ref store.lastExperimentId));
        }

        public Task<long?> FindExperimentIdAsync(long trainingId, CancellationToken cancellationToken)
        {
            store.CheckAvailable();
            return Task.FromResult(store.FindTraining(trainingId)?.ExperimentId);
        }

        // The lock of the row is a matter of the real database. What must be locked before it is checked here.
        public Task<Experiment?> LockExperimentAsync(long id, CancellationToken cancellationToken)
        {
            store.CheckAvailable();
            Assert.IsTrue(locksPresets, "The presets are locked first.");
            Assert.IsEmpty(loadedTrainings, "The trainings are loaded after the lock of the experiment.");
            return Task.FromResult(store.FindExperiment(id));
        }

        public Task<IReadOnlyList<VariantState>> GetVariantsAsync(long experimentId, CancellationToken cancellationToken)
        {
            store.CheckAvailable();
            return Task.FromResult<IReadOnlyList<VariantState>>(
            [
                .. store.GetVariants(experimentId).OrderBy(training => training.Id)
                    .Select(training => new VariantState(training.Id, training.State)),
            ]);
        }

        public void Add(Experiment experiment) => addedExperiments.Add(experiment);

        public void Remove(Experiment experiment) => removedExperiments.Add(experiment);

        private bool HasOtherWithName(Experiment experiment) => store.experiments.Values.Any(
            other => other.Id != experiment.Id && other.NormalizedName == experiment.NormalizedName);

        /// <summary>Called under the lock, before anything is changed.</summary>
        private void CheckExperiments(SeriesSave save)
        {
            // The unique indexes.
            if (addedExperiments.Exists(experiment => experiment.RequestKey is { } key
                && store.experiments.Values.Any(other => other.RequestKey == key)))
            {
                throw new RequestKeyTakenException();
            }

            if (addedExperiments.Exists(HasOtherWithName))
            {
                throw new ExperimentNameRefusedException();
            }

            // The reference of the trainings.
            if (addedTrainings.Exists(training => training.ExperimentId is { } id
                    && !store.experiments.ContainsKey(id) && !addedExperiments.Exists(experiment => experiment.Id == id))
                || removedExperiments.Exists(experiment => store.trainings.Values.Any(
                    training => training.ExperimentId == experiment.Id && !save.RemovedTrainings.Contains(training.Id))))
            {
                throw new InvalidOperationException("A training without its experiment.");
            }
        }

        /// <summary>Called under the lock.</summary>
        private void CommitExperiments()
        {
            foreach (var experiment in addedExperiments)
            {
                store.experiments.Add(experiment.Id, experiment);
            }

            foreach (var experiment in removedExperiments)
            {
                store.experiments.Remove(experiment.Id);
            }
        }
    }
}
