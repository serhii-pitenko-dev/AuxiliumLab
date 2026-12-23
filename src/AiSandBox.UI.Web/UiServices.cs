using AiSandBox.UI.Web.Api;
using AiSandBox.UI.Web.Shell;
using Microsoft.Extensions.DependencyInjection.Extensions;
using MudBlazor;
using MudBlazor.Services;

namespace AiSandBox.UI.Web;

internal static class UiServices
{
    /// <summary>Everything that the pages use, except <see cref="IApiClient"/>.</summary>
    public static IServiceCollection AddUi(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddMudServices(options =>
        {
            options.SnackbarConfiguration.PositionClass = Defaults.Classes.Position.BottomRight;
            options.SnackbarConfiguration.VisibleStateDuration = 8000;
            options.SnackbarConfiguration.ShowTransitionDuration = 200;
            options.SnackbarConfiguration.HideTransitionDuration = 500;
        });

        return services
            .AddScoped<NotificationHistory>()
            .AddScoped<Notifications>()
            .AddScoped<ServerAvailability>()
            .AddScoped<ApiReader>()
            .AddScoped<CommandSender>();
    }
}
