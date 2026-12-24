using AiSandBox.Decision.Contracts;
using AiSandBox.Integrations.AI.Models;
using AiSandBox.Integrations.AI.Training;
using AiSandBox.Simulation.Contracts;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

namespace AiSandBox.Integrations.AI;

public static class IntegrationsAIModule
{
    private const string TrainerAddressKey = "Trainer:Address";

    /// <summary>The port of the service <c>trainer</c> in <c>compose.yaml</c>.</summary>
    private const string DefaultTrainerAddress = "http://127.0.0.1:15451";

    /// <summary>Connects to nothing: the trainer can be off. The caller also registers logging.</summary>
    public static IServiceCollection AddIntegrationsAI(this IServiceCollection services, IConfiguration configuration)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<IModelEvaluatorFactory, OnnxModelEvaluatorFactory>();
        services.AddSingleton<ITrainer>(provider => new GrpcTrainer(
            configuration[TrainerAddressKey] is { } address && !string.IsNullOrWhiteSpace(address)
                ? address
                : DefaultTrainerAddress,
            provider.GetRequiredService<TimeProvider>(),
            provider.GetRequiredService<ILogger<GrpcTrainer>>()));
        return services;
    }
}
