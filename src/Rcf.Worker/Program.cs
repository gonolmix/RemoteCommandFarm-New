using System;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Rcf.Infrastructure.WorkerExecution;

var builder = Host.CreateApplicationBuilder(args);

builder.Logging.ClearProviders();
builder.Logging.AddConsole();

var config = builder.Configuration;

var options = new WorkerOptions
{
    WorkerId = Guid.TryParse(config["Worker:WorkerId"], out var workerId)
        ? workerId
        : Guid.NewGuid(),

    Name = config["Worker:Name"] ?? Environment.MachineName,

    DispatcherHost = config["Worker:DispatcherHost"] ?? "127.0.0.1",

    DispatcherTcpPort = int.TryParse(config["Worker:DispatcherTcpPort"], out var tcpPort)
        ? tcpPort
        : 9000,

    DispatcherUdpPort = int.TryParse(config["Worker:DispatcherUdpPort"], out var udpPort)
        ? udpPort
        : 9001,

    MaxParallelCommands = int.TryParse(config["Worker:MaxParallelCommands"], out var maxParallel)
        ? maxParallel
        : 2,

    HeartbeatInterval = TimeSpan.FromSeconds(
        double.TryParse(config["Worker:HeartbeatIntervalSeconds"], out var heartbeatSeconds)
            ? heartbeatSeconds
            : 5),

    DefaultTimeoutMs = int.TryParse(config["Worker:DefaultTimeoutMs"], out var defaultTimeoutMs)
        ? defaultTimeoutMs
        : 60_000,

    Token = config["Worker:Token"]
};

using var app = builder.Build();

var lifetime = app.Services.GetRequiredService<IHostApplicationLifetime>();

using var metrics = new WorkerMetricsProvider();

var executor = new WorkerCommandExecutor();

var agent = new WorkerAgent(options, executor, metrics);

Console.WriteLine(
    $"Исполнитель {options.Name} запускается. " +
    $"Диспетчер: {options.DispatcherHost}:{options.DispatcherTcpPort}");

var agentTask = agent.RunAsync(lifetime.ApplicationStopping);

var hostTask = app.RunAsync();

var completedTask = await Task.WhenAny(agentTask, hostTask);

if (completedTask == agentTask)
{
    lifetime.StopApplication();
}

await hostTask;

try
{
    await agentTask;
}
catch (OperationCanceledException)
{
    // ignore
}
catch
{
    // ignore
}

Console.WriteLine("Исполнитель остановлен.");