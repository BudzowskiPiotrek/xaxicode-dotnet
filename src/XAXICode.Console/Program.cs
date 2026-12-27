using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Terminal.Gui.App;
using XAXICode.Application;
using XAXICode.Console.Mvc.Controllers;
using XAXICode.Console.Mvc.Views;
using XAXICode.Infrastructure;

var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
{
    Args = args,
    ContentRootPath = AppContext.BaseDirectory
});

// ----------------------------------------------------- Logging
builder.Logging.ClearProviders();
builder.Logging.AddConsole();

// ----------------------------------------------------- Application and Infrastructure
builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);

// ----------------------------------------------------- Host
using var host = builder.Build();
await host.StartAsync();

// ----------------------------------------------------- Console MVC
using IApplication app = Application.Create();
app.Init();

using var view = new ConsoleView();
var controller = new ConsoleController(app, view, host.Services.GetRequiredService<IServiceScopeFactory>());
await controller.InitializeAsync();

app.Run(view.Window);

await host.StopAsync();
