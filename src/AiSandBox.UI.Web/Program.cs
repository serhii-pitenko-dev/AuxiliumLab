using System.Globalization;
using AiSandBox.UI.Web;
using AiSandBox.UI.Web.Api;
using AiSandBox.UI.Web.Shell;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;

CultureInfo.DefaultThreadCurrentCulture = Format.Culture;
CultureInfo.DefaultThreadCurrentUICulture = Format.Culture;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

// The time limits are per call, in ApiReader and CommandSender.
builder.Services.AddScoped(_ => new HttpClient
{
    BaseAddress = new Uri(builder.HostEnvironment.BaseAddress),
    Timeout = Timeout.InfiniteTimeSpan,
});
builder.Services.AddScoped<IApiClient, ApiClient>();
builder.Services.AddUi();

await builder.Build().RunAsync();
