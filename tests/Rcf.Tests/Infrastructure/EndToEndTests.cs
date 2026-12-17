using System.Net;
using System.Net.Sockets;
using Rcf.Application.UseCases.CancelCommand;
using Rcf.Application.UseCases.FailWorkerCommands;
using Rcf.Application.UseCases.HandleCommandResult;
using Rcf.Application.UseCases.ProcessHeartbeat;
using Rcf.Application.UseCases.RegisterWorker;
using Rcf.Application.UseCases.SubmitCommand;
using Rcf.Infrastructure.Balancing;
using Rcf.Infrastructure.Client;
using Rcf.Infrastructure.Commands;
using Rcf.Infrastructure.Common;
using Rcf.Infrastructure.Dispatching;
using Rcf.Infrastructure.WorkerExecution;
using Rcf.Infrastructure.Workers;

namespace Rcf.Tests.Infrastructure;

public sealed class EndToEndTests : IAsyncLifetime
{
    private static readonly TimeSpan WaitLimit = TimeSpan.FromSeconds(20);

    private readonly InMemoryWorkerDirectory _workers = new();
    private readonly RecordingCommandLog _log = new();
    private readonly CancellationTokenSource _workerStop = new();
    private DispatcherServerOptions _options = null!;
    private DispatcherServer _server = null!;
    private UdpHeartbeatListener _listener = null!;
    private Task? _workerTask;

    public Task InitializeAsync()
    {
        _options = new DispatcherServerOptions
        {
            ListenHost = "127.0.0.1",
            Port = FreeTcpPort(),
            UdpPort = FreeUdpPort(),
            SharedToken = "test"
        };
        var time = new SystemTimeProvider();
        var commands = new InMemoryActiveCommandStore();
        var clients = new ClientSessionRegistry();
        var workerSessions = new WorkerSessionRegistry();
        _server = new DispatcherServer(
            _options,
            clients,
            workerSessions,
            new SubmitCommandUseCase(time, commands, _workers, new CpuRamLoadBalancer(), workerSessions, clients, _log),
            new CancelCommandUseCase(time, commands, workerSessions, clients, _log),
            new RegisterWorkerUseCase(time, _workers),
            new HandleCommandResultUseCase(time, commands, clients, _log),
            new FailWorkerCommandsUseCase(time, commands, clients, _log),
            _workers,
            time);
        _listener = new UdpHeartbeatListener(_options, new ProcessHeartbeatUseCase(time, _workers));
        _server.Start();
        _listener.Start();
        return Task.CompletedTask;
    }

    public async Task DisposeAsync()
    {
        _workerStop.Cancel();
        if (_workerTask is not null)
        {
            await Task.WhenAny(_workerTask, Task.Delay(5000));
        }
        await _listener.StopAsync();
        await _server.StopAsync();
        _workerStop.Dispose();
    }

    [Fact]
    public async Task Command_IsExecutedByWorkerAndResultReturnsToClient()
    {
        await StartWorkerAsync("e2e-worker");
        await using var client = await ConnectClientAsync();
        var accepted = Listen<CommandAcceptedEventArgs>(handler => client.CommandAccepted += handler);
        var result = Listen<CommandResultEventArgs>(handler => client.CommandResultReceived += handler);

        await client.ExecuteCommandAsync("echo rcf-e2e", 10_000);

        var acceptedArgs = await WaitAsync(accepted);
        var resultArgs = await WaitAsync(result);
        Assert.Equal(acceptedArgs.CommandId, resultArgs.CommandId);
        Assert.Equal("completed", resultArgs.Status);
        Assert.Equal(0, resultArgs.ExitCode);
        Assert.Contains("rcf-e2e", resultArgs.StdOut);
        Assert.Contains(_log.Entries, entry => entry.CommandId == resultArgs.CommandId);
    }

    [Fact]
    public async Task WorkersList_ContainsRegisteredWorker()
    {
        await StartWorkerAsync("list-worker");
        await using var client = await ConnectClientAsync();
        var list = Listen<WorkersListEventArgs>(handler => client.WorkersListReceived += handler);

        await client.RequestWorkersAsync();

        var args = await WaitAsync(list);
        var worker = Assert.Single(args.Workers);
        Assert.Equal("list-worker", worker.Name);
        Assert.Equal("Online", worker.Status);
        Assert.True(worker.IsConnected);
        Assert.Equal(2, worker.MaxParallelCommands);
        Assert.NotNull(worker.LastHeartbeatAtUtc);
    }

    [Fact]
    public async Task Command_WithoutWorkers_ReturnsError()
    {
        await using var client = await ConnectClientAsync();
        var error = Listen<DispatcherErrorEventArgs>(handler => client.ErrorReceived += handler);

        await client.ExecuteCommandAsync("echo nobody", null);

        var args = await WaitAsync(error);
        Assert.Equal("Нет доступных исполнителей.", args.Message);
    }

    [Fact]
    public async Task Command_CanBeCancelledFromClient()
    {
        await StartWorkerAsync("cancel-worker");
        await using var client = await ConnectClientAsync();
        var accepted = Listen<CommandAcceptedEventArgs>(handler => client.CommandAccepted += handler);
        var cancelResponse = Listen<CancelCommandResponseEventArgs>(handler => client.CancelResponseReceived += handler);
        var result = Listen<CommandResultEventArgs>(handler => client.CommandResultReceived += handler);
        var longCommand = OperatingSystem.IsWindows() ? "ping -n 30 127.0.0.1 > nul" : "sleep 30";

        await client.ExecuteCommandAsync(longCommand, 60_000);
        var acceptedArgs = await WaitAsync(accepted);
        await Task.Delay(500);
        await client.CancelCommandAsync(acceptedArgs.CommandId);

        var responseArgs = await WaitAsync(cancelResponse);
        var resultArgs = await WaitAsync(result);
        Assert.True(responseArgs.Success);
        Assert.Equal("cancelled", resultArgs.Status);
    }

    [Fact]
    public async Task Command_LongerThanTimeout_EndsWithTimeout()
    {
        await StartWorkerAsync("timeout-worker");
        await using var client = await ConnectClientAsync();
        var result = Listen<CommandResultEventArgs>(handler => client.CommandResultReceived += handler);
        var longCommand = OperatingSystem.IsWindows() ? "ping -n 30 127.0.0.1 > nul" : "sleep 30";

        await client.ExecuteCommandAsync(longCommand, 1000);

        var resultArgs = await WaitAsync(result);
        Assert.Equal("timeout", resultArgs.Status);
    }

    private async Task StartWorkerAsync(string name)
    {
        var options = new WorkerOptions
        {
            WorkerId = Guid.NewGuid(),
            Name = name,
            DispatcherHost = "127.0.0.1",
            DispatcherTcpPort = _options.Port,
            DispatcherUdpPort = _options.UdpPort,
            MaxParallelCommands = 2,
            HeartbeatInterval = TimeSpan.FromMilliseconds(200),
            Token = "test"
        };
        var agent = new WorkerAgent(options, new WorkerCommandExecutor(), new WorkerMetricsProvider());
        _workerTask = agent.RunAsync(_workerStop.Token);
        var deadline = DateTimeOffset.UtcNow + WaitLimit;
        while (true)
        {
            var worker = await _workers.GetByIdAsync(options.WorkerId);
            if (worker is not null && worker.CanAcceptCommands(DateTimeOffset.UtcNow, TimeSpan.FromSeconds(15)))
                return;
            if (DateTimeOffset.UtcNow > deadline)
                throw new TimeoutException("Исполнитель не подключился к диспетчеру.");
            await Task.Delay(50);
        }
    }

    private async Task<DispatcherClient> ConnectClientAsync()
    {
        var client = new DispatcherClient(new DispatcherClientOptions { Host = "127.0.0.1", Port = _options.Port });
        await client.ConnectAsync();
        return client;
    }

    private static TaskCompletionSource<T> Listen<T>(Action<EventHandler<T>> subscribe)
    {
        var source = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        subscribe((_, args) => source.TrySetResult(args));
        return source;
    }

    private static async Task<T> WaitAsync<T>(TaskCompletionSource<T> source)
    {
        var completed = await Task.WhenAny(source.Task, Task.Delay(WaitLimit));
        if (completed != source.Task)
            throw new TimeoutException("Ответ диспетчера не получен.");
        return await source.Task;
    }

    private static int FreeTcpPort()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return port;
    }

    private static int FreeUdpPort()
    {
        using var udp = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
        return ((IPEndPoint)udp.Client.LocalEndPoint!).Port;
    }
}
