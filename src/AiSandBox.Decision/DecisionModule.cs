using AiSandBox.Decision.Application;
using AiSandBox.Simulation.Contracts;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace AiSandBox.Decision;

public static class DecisionModule
{
    /// <summary>The caller also registers an <see cref="Contracts.IModelEvaluatorFactory"/>, if it loads trained models.</summary>
    public static IServiceCollection AddDecision(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton<IDecisionService, DecisionService>();
        services.AddSingleton<IModelInputs, ModelInputs>();
        services.AddSingleton<ITrainedModelLoader, TrainedModelLoader>();
        return services;
    }
}
