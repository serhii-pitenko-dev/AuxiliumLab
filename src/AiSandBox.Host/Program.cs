using AiSandBox.Api.Dtos;
using AiSandBox.Decision;
using AiSandBox.Host.ErrorHandling;
using AiSandBox.Host.Health;
using AiSandBox.Host.LiveRuns;
using AiSandBox.Host.Series;
using AiSandBox.Host.Validation;
using AiSandBox.Integrations.AI;
using AiSandBox.Simulation;
using AiSandBox.Statistics;
using FluentValidation;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSerilog((services, logger) => logger
    .ReadFrom.Configuration(builder.Configuration)
    .ReadFrom.Services(services));

// Without an endpoint the OTLP exporter would send to its default address, so it is registered only when one is set.
var exportTelemetry = !string.IsNullOrWhiteSpace(builder.Configuration["OTEL_EXPORTER_OTLP_ENDPOINT"]);
builder.Services.AddOpenTelemetry()
    .WithTracing(tracing =>
    {
        tracing.AddAspNetCoreInstrumentation().AddHttpClientInstrumentation();
        if (exportTelemetry)
        {
            tracing.AddOtlpExporter();
        }
    })
    .WithMetrics(metrics =>
    {
        metrics.AddAspNetCoreInstrumentation().AddHttpClientInstrumentation();
        if (exportTelemetry)
        {
            metrics.AddOtlpExporter();
        }
    });

builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ApiExceptionHandler>();
builder.Services.AddControllers()
    .ConfigureApiBehaviorOptions(options => options.InvalidModelStateResponseFactory = InvalidRequest.ToResponse)
    // The messages of the JSON reader name our types.
    .AddJsonOptions(options => options.AllowInputFormatterExceptionMessages = false);
builder.Services.AddSingleton<DatabaseHealthCheck>();

// Otherwise the validators would answer in the language of the computer.
ValidatorOptions.Global.LanguageManager.Enabled = false;
builder.Services.AddSingleton<IValidator<StartSeriesDto>, StartSeriesDtoValidator>();
builder.Services.AddSingleton<IValidator<ResumeSeriesDto>, ResumeSeriesDtoValidator>();
builder.Services.AddSingleton<IValidator<PageDto>, PageDtoValidator>();
builder.Services.AddSingleton<IValidator<SeriesFilterDto>, SeriesFilterDtoValidator>();
builder.Services.AddSingleton<IValidator<CompareSeriesDto>, CompareSeriesDtoValidator>();
builder.Services.AddSingleton<IValidator<StartLiveRunDto>, StartLiveRunDtoValidator>();
builder.Services.AddSingleton<IValidator<StepRangeDto>, StepRangeDtoValidator>();
builder.Services.AddSingleton<IValidator<MapAfterStepDto>, MapAfterStepDtoValidator>();
builder.Services.AddSingleton<IValidator<SavePresetDto>, SavePresetDtoValidator>();
builder.Services.AddSingleton<IValidator<StartTrainingDto>, StartTrainingDtoValidator>();
builder.Services.AddSingleton<IValidator<StartExperimentDto>, StartExperimentDtoValidator>();
builder.Services.AddSingleton<IValidator<RenameTrainingDto>, RenameTrainingDtoValidator>();
builder.Services.AddSingleton<IValidator<ProposedStagesQueryDto>, ProposedStagesQueryDtoValidator>();
builder.Services.AddSingleton<IValidator<TrainingPointsQueryDto>, TrainingPointsQueryDtoValidator>();

builder.Services
    .AddSimulation(builder.Configuration)
    .AddDecision(builder.Configuration)
    .AddIntegrationsAI(builder.Configuration)
    .AddStatistics(builder.Configuration);

// The worker handles its own faults. One that it does not handle is logged by the framework and must not stop the API.
builder.Services.Configure<HostOptions>(options =>
    options.BackgroundServiceExceptionBehavior = BackgroundServiceExceptionBehavior.Ignore);
builder.Services.AddHostedService<QueueWorkerService>();
builder.Services.AddHostedService<LiveRunShutdownService>();

var app = builder.Build();

// Outside the exception handler, so the request line shows the status the client receives.
app.UseSerilogRequestLogging();
app.UseExceptionHandler();

app.MapControllers();
// Unknown API paths are 404; without this rule the client's index.html fallback would answer them with 200.
app.MapFallback("/api/{**path}", () => Results.NotFound());
app.MapStaticAssets();

await app.RunAsync();
