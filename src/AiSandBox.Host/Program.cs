using AiSandBox.Decision;
using AiSandBox.Host.ErrorHandling;
using AiSandBox.Host.Health;
using AiSandBox.Simulation;
using AiSandBox.Statistics;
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
builder.Services.AddControllers();
builder.Services.AddSingleton<DatabaseHealthCheck>();

builder.Services
    .AddSimulation(builder.Configuration)
    .AddDecision(builder.Configuration)
    .AddStatistics(builder.Configuration);

var app = builder.Build();

// Outside the exception handler, so the request line shows the status the client receives.
app.UseSerilogRequestLogging();
app.UseExceptionHandler();

app.MapControllers();
// Unknown API paths are 404; without this rule the client's index.html fallback would answer them with 200.
app.MapFallback("/api/{**path}", () => Results.NotFound());
app.MapStaticAssets();

await app.RunAsync();
