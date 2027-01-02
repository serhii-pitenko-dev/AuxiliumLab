using AiSandBox.Simulation.Application;
using AiSandBox.Simulation.Application.Commands.CancelLiveRun;
using AiSandBox.Simulation.Application.Commands.CancelSeries;
using AiSandBox.Simulation.Application.Commands.CancelTraining;
using AiSandBox.Simulation.Application.Commands.DeleteExperiment;
using AiSandBox.Simulation.Application.Commands.DeletePreset;
using AiSandBox.Simulation.Application.Commands.DeleteRecording;
using AiSandBox.Simulation.Application.Commands.DeleteRecordings;
using AiSandBox.Simulation.Application.Commands.RenameTraining;
using AiSandBox.Simulation.Application.Commands.ResumeSeries;
using AiSandBox.Simulation.Application.Commands.SaveLiveRun;
using AiSandBox.Simulation.Application.Commands.SavePreset;
using AiSandBox.Simulation.Application.Commands.StartExperiment;
using AiSandBox.Simulation.Application.Commands.StartLiveRun;
using AiSandBox.Simulation.Application.Commands.StartSeries;
using AiSandBox.Simulation.Application.Commands.StartTraining;
using AiSandBox.Simulation.Application.Commands.StopAllSeries;
using AiSandBox.Simulation.Application.Commands.StopExperiment;
using AiSandBox.Simulation.Application.Commands.StopLiveRun;
using AiSandBox.Simulation.Application.Commands.StopSeries;
using AiSandBox.Simulation.Application.Experiments;
using AiSandBox.Simulation.Application.LiveRuns;
using AiSandBox.Simulation.Application.Queries.GetDefaultThreads;
using AiSandBox.Simulation.Application.Queries.GetExperiment;
using AiSandBox.Simulation.Application.Queries.GetLiveRun;
using AiSandBox.Simulation.Application.Queries.GetLiveRunState;
using AiSandBox.Simulation.Application.Queries.GetLiveRunSteps;
using AiSandBox.Simulation.Application.Queries.GetRecording;
using AiSandBox.Simulation.Application.Queries.GetRecordingState;
using AiSandBox.Simulation.Application.Queries.GetRecordingSteps;
using AiSandBox.Simulation.Application.Queries.GetSeries;
using AiSandBox.Simulation.Application.Queries.GetSeriesResults;
using AiSandBox.Simulation.Application.Queries.GetTraining;
using AiSandBox.Simulation.Application.Queries.GetTrainingPoints;
using AiSandBox.Simulation.Application.Queries.ListExperiments;
using AiSandBox.Simulation.Application.Queries.ListModels;
using AiSandBox.Simulation.Application.Queries.ListPresets;
using AiSandBox.Simulation.Application.Queries.ListRecordingIds;
using AiSandBox.Simulation.Application.Queries.ListRecordings;
using AiSandBox.Simulation.Application.Queries.ListSeries;
using AiSandBox.Simulation.Application.Queries.ListSeriesIds;
using AiSandBox.Simulation.Application.Queries.ListTrainingIds;
using AiSandBox.Simulation.Application.Queries.ListTrainings;
using AiSandBox.Simulation.Application.Recordings;
using AiSandBox.Simulation.Application.Trainings;
using AiSandBox.Simulation.Application.Viewing;
using AiSandBox.Simulation.Contracts;
using AiSandBox.Simulation.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace AiSandBox.Simulation;

public static class SimulationModule
{
    /// <summary>
    /// The caller also registers logging, an <see cref="IDecisionService"/>, and for the queue and the trainings an
    /// <see cref="ITrainer"/>, <see cref="IModelInputs"/> and <see cref="ITrainedModelLoader"/>, unless it needs only the
    /// database. A
    /// <see cref="TimeProvider"/> or <see cref="ProcessorCount"/> of its own replaces the one of this computer.
    /// </summary>
    public static IServiceCollection AddSimulation(this IServiceCollection services, IConfiguration configuration)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.TryAddSingleton(new ProcessorCount(Environment.ProcessorCount));
        services.TryAddSingleton(new RecordingBuffer(RecordingBuffer.DefaultBytes));

        services.AddSingleton<IEpisodeRunner, EpisodeRunner>();
        services.AddSingleton<SeriesDatabase>();
        services.AddSingleton<QueueCoordinator>();
        services.AddSingleton<IQueueWorker, QueueWorker>();
        services.AddSingleton<TrainingRunFactory>();
        services.AddSingleton<RunningTimeLeft>();
        services.AddSingleton<RecordingKeeper>();
        services.AddSingleton<LiveRunKeeper>();
        services.AddSingleton<ILiveRunShutdown, LiveRunShutdown>();

        services.AddSingleton<IStartSeries, StartSeriesHandler>();
        services.AddSingleton<IStopSeries, StopSeriesHandler>();
        services.AddSingleton<IStopAllSeries, StopAllSeriesHandler>();
        services.AddSingleton<IResumeSeries, ResumeSeriesHandler>();
        services.AddSingleton<ICancelSeries, CancelSeriesHandler>();
        services.AddSingleton<IDeleteRecordings, DeleteRecordingsHandler>();
        services.AddSingleton<IDeleteRecording, DeleteRecordingHandler>();
        services.AddSingleton<IGetSeries, GetSeriesHandler>();
        services.AddSingleton<IListSeries, ListSeriesHandler>();
        services.AddSingleton<IListSeriesIds, ListSeriesIdsHandler>();
        services.AddSingleton<IListRecordings, ListRecordingsHandler>();
        services.AddSingleton<IListRecordingIds, ListRecordingIdsHandler>();
        services.AddSingleton<IGetRecording, GetRecordingHandler>();
        services.AddSingleton<IGetRecordingSteps, GetRecordingStepsHandler>();
        services.AddSingleton<IGetRecordingState, GetRecordingStateHandler>();
        services.AddSingleton<IGetSeriesResults, GetSeriesResultsHandler>();
        services.AddSingleton<IListPresets, ListPresetsHandler>();
        services.AddSingleton<ISavePreset, SavePresetHandler>();
        services.AddSingleton<IDeletePreset, DeletePresetHandler>();
        services.AddSingleton<IStartLiveRun, StartLiveRunHandler>();
        services.AddSingleton<IStopLiveRun, StopLiveRunHandler>();
        services.AddSingleton<ICancelLiveRun, CancelLiveRunHandler>();
        services.AddSingleton<ISaveLiveRun, SaveLiveRunHandler>();
        services.AddSingleton<IGetLiveRun, GetLiveRunHandler>();
        services.AddSingleton<IGetLiveRunSteps, GetLiveRunStepsHandler>();
        services.AddSingleton<IGetLiveRunState, GetLiveRunStateHandler>();
        services.AddSingleton<IGetDefaultThreads, GetDefaultThreadsHandler>();

        services.AddSingleton<IStartTraining, StartTrainingHandler>();
        services.AddSingleton<IRenameTraining, RenameTrainingHandler>();
        services.AddSingleton<ICancelTraining, CancelTrainingHandler>();
        services.AddSingleton<VariantDeletion>();
        services.AddSingleton<IStartExperiment, StartExperimentHandler>();
        services.AddSingleton<IStopExperiment, StopExperimentHandler>();
        services.AddSingleton<IDeleteExperiment, DeleteExperimentHandler>();
        services.AddSingleton<IGetExperiment, GetExperimentHandler>();
        services.AddSingleton<IListExperiments, ListExperimentsHandler>();
        services.AddSingleton<IGetTraining, GetTrainingHandler>();
        services.AddSingleton<IListTrainings, ListTrainingsHandler>();
        services.AddSingleton<IListTrainingIds, ListTrainingIdsHandler>();
        services.AddSingleton<IGetTrainingPoints, GetTrainingPointsHandler>();
        services.AddSingleton<IListModels, ListModelsHandler>();

        services.AddSingleton<ILiveRunIds, LiveRunIds>();
        services.AddSingleton<ISeriesConfiguration, SeriesConfiguration>();
        services.AddSingleton<ISeriesUnitOfWorkFactory, SeriesUnitOfWorkFactory>();
        services.AddSingleton<DatabaseReader>();
        services.AddSingleton<IGetSeriesReader, SeriesReader>();
        services.AddSingleton<IListSeriesReader, SeriesReader>();
        services.AddSingleton<IListSeriesIdsReader, SeriesReader>();
        services.AddSingleton<IListRecordingsReader, SeriesReader>();
        services.AddSingleton<IListRecordingIdsReader, SeriesReader>();
        services.AddSingleton<IGetRecordingReader, SeriesReader>();
        services.AddSingleton<IGetSeriesResultsReader, SeriesReader>();
        services.AddSingleton<IListPresetsReader, SeriesReader>();
        services.AddSingleton<IGetTrainingReader, TrainingReader>();
        services.AddSingleton<IListTrainingsReader, TrainingReader>();
        services.AddSingleton<IListTrainingIdsReader, TrainingReader>();
        services.AddSingleton<IGetTrainingPointsReader, TrainingReader>();
        services.AddSingleton<IListModelsReader, TrainingReader>();
        services.AddSingleton<IStartedTrainingReader, TrainingReader>();
        services.AddSingleton<IModelToPlayReader, TrainingReader>();
        services.AddSingleton<IStartedExperimentReader, ExperimentReader>();
        services.AddSingleton<IGetExperimentReader, ExperimentReader>();
        services.AddSingleton<IListExperimentsReader, ExperimentReader>();

        // Also registers the context itself as a scoped service, which the migration runner and dotnet ef use.
        services.AddDbContextFactory<SimulationDbContext>(options => options
            .UseNpgsql(
                configuration.GetConnectionString(SimulationDbContext.ConnectionStringName),
                npgsql => npgsql
                    .MigrationsAssembly("AiSandBox.Migrations")
                    .MigrationsHistoryTable(HistoryRepository.DefaultTableName, SimulationDbContext.Schema))
            .AddInterceptors(SaveBatchPreparation.Instance));
        return services;
    }
}
