using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace AiSandBox.Decision;

public static class DecisionModule
{
    public static IServiceCollection AddDecision(this IServiceCollection services, IConfiguration configuration)
    {
        return services;
    }
}
