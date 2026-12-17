using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Rcf.Application.Abstractions;
using Rcf.Application.UseCases.CancelCommand;
using Rcf.Application.UseCases.FailWorkerCommands;
using Rcf.Application.UseCases.HandleCommandResult;
using Rcf.Application.UseCases.ProcessHeartbeat;
using Rcf.Application.UseCases.RegisterWorker;
using Rcf.Application.UseCases.SubmitCommand;
using Rcf.Infrastructure.Balancing;
using Rcf.Infrastructure.Commands;
using Rcf.Infrastructure.Common;
using Rcf.Infrastructure.Dispatching;
using Rcf.Infrastructure.Logging;
using Rcf.Infrastructure.Workers;
using System;
using System.IO;

var builder = Host.CreateApplicationBuilder(args);

builder.Logging.ClearProviders();
builder.Logging.AddConsole();

var listenHost = builder.Configuration["Dispatcher:ListenHost"] ?? "127.0.0.1";

var portValue = builder.Configuration["Dispatcher:Port"];
var port = int.TryParse(portValue, out var parsedPort) ? parsedPort : 9000;

var udpPortValue = builder.Configuration["Dispatcher:UdpPort"];
var udpPort = int.TryParse(udpPortValue, out var parsedUdpPort) ? parsedUdpPort : 9001;

var token = builder.Configuration["Dispatcher:Token"];

var dispatcherOptions = new DispatcherServerOptions
{
    ListenHost = listenHost,
    Port = port,
    UdpPort = udpPort,
    SharedToken = token
};

var logPath = Path.Combine(
    AppContext.BaseDirectory,
    "logs",
    "commands.jsonl");

builder.Services.AddSingleton(dispatcherOptions);

builder.Services.AddSingleton<ITimeProvider, SystemTimeProvider>();
builder.Services.AddSingleton<IWorkerDirectory, InMemoryWorkerDirectory>();
builder.Services.AddSingleton<IActiveCommandStore, InMemoryActiveCommandStore>();
builder.Services.AddSingleton<ILoadBalancer, CpuRamLoadBalancer>();
builder.Services.AddSingleton<ICommandLog>(_ => new JsonlCommandLog(logPath));

builder.Services.AddSingleton<ClientSessionRegistry>();
builder.Services.AddSingleton<WorkerSessionRegistry>();

builder.Services.AddSingleton<IClientNotificationGateway>(
    sp => sp.GetRequiredService<ClientSessionRegistry>());

builder.Services.AddSingleton<IWorkerCommandGateway>(
    sp => sp.GetRequiredService<WorkerSessionRegistry>());

builder.Services.AddSingleton<SubmitCommandUseCase>();
builder.Services.AddSingleton<CancelCommandUseCase>();
builder.Services.AddSingleton<RegisterWorkerUseCase>();
builder.Services.AddSingleton<ProcessHeartbeatUseCase>();
builder.Services.AddSingleton<HandleCommandResultUseCase>();
builder.Services.AddSingleton<FailWorkerCommandsUseCase>();

builder.Services.AddSingleton<DispatcherServer>();
builder.Services.AddSingleton<UdpHeartbeatListener>();

using var app = builder.Build();

var server = app.Services.GetRequiredService<DispatcherServer>();
var heartbeatListener = app.Services.GetRequiredService<UdpHeartbeatListener>();

server.Start();
heartbeatListener.Start();

Console.WriteLine(
    $"Диспетчер запущен: {dispatcherOptions.ListenHost}:{dispatcherOptions.Port}");

Console.WriteLine(
    $"UDP heartbeat listener запущен на порту: {dispatcherOptions.UdpPort}");

Console.WriteLine("Для остановки нажми Ctrl+C.");

await app.RunAsync();

await heartbeatListener.StopAsync();
await server.StopAsync();

Console.WriteLine("Диспетчер остановлен.");