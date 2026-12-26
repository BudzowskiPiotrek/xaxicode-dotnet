using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using XAXICode.Application;
using XAXICode.Infrastructure;

var builder = Host.CreateApplicationBuilder(args);

// ----------------------------------------------------- Logging
builder.Logging.ClearProviders();
builder.Logging.AddConsole();

// ----------------------------------------------------- Application and Infrastructure
builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);

// ----------------------------------------------------- Host
using var host = builder.Build();
await host.StartAsync();

Console.WriteLine("XAXICode is ready.");

await host.StopAsync();
