using System.Text;
using DotNetEnv;
using JobFinder.Cli;
using JobFinder.Features.Admin;
using JobFinder.Features.Alerts;
using JobFinder.Features.Applying;
using JobFinder.Features.Bot;
using JobFinder.Features.Fetching;
using JobFinder.Features.Run;
using JobFinder.Features.Scoring;
using JobFinder.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

Console.OutputEncoding = Encoding.UTF8;

// Secrets live in .env as Section__Key environment variables; real environment variables win.
Env.NoClobber().TraversePath().Load();

var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
{
    Args = [],
    ContentRootPath = AppContext.BaseDirectory,
});

// Your own settings sit in the working directory and override appsettings.json; environment variables still win.
builder.Configuration
    .AddJsonFile(Path.Combine(Directory.GetCurrentDirectory(), "jobfinder.json"), optional: true)
    .AddEnvironmentVariables();

builder.Logging.ClearProviders().AddConsole();

builder.Services
    .AddInfrastructure(builder.Configuration)
    .AddFetching()
    .AddScoring()
    .AddAlerts()
    .AddApplying()
    .AddRun()
    .AddBot()
    .AddAdmin();

using var host = builder.Build();
return await CommandLine.Build(host.Services).Parse(args).InvokeAsync();
