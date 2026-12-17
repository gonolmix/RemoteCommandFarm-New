using Rcf.Application.UseCases.CancelCommand;
using Rcf.Application.UseCases.FailWorkerCommands;
using Rcf.Application.UseCases.HandleCommandResult;
using Rcf.Application.UseCases.ProcessHeartbeat;
using Rcf.Application.UseCases.RegisterWorker;
using Rcf.Application.UseCases.SubmitCommand;
using Rcf.Domain.Workers;
using Rcf.Infrastructure.Balancing;
using Rcf.Infrastructure.Commands;
using Rcf.Infrastructure.Workers;

namespace Rcf.Tests.Application;

public sealed class UseCaseHarness
{
    public UseCaseHarness()
    {
        Submit = new SubmitCommandUseCase(Time, Commands, Workers, Balancer, WorkerGateway, ClientGateway, Log);
        Cancel = new CancelCommandUseCase(Time, Commands, WorkerGateway, ClientGateway, Log);
        HandleResult = new HandleCommandResultUseCase(Time, Commands, ClientGateway, Log);
        FailWorker = new FailWorkerCommandsUseCase(Time, Commands, ClientGateway, Log);
        Register = new RegisterWorkerUseCase(Time, Workers);
        Heartbeat = new ProcessHeartbeatUseCase(Time, Workers);
    }

    public FakeTimeProvider Time { get; } = new(TestData.Start);

    public InMemoryActiveCommandStore Commands { get; } = new();

    public InMemoryWorkerDirectory Workers { get; } = new();

    public CpuRamLoadBalancer Balancer { get; } = new();

    public RecordingWorkerGateway WorkerGateway { get; } = new();

    public RecordingClientGateway ClientGateway { get; } = new();

    public RecordingCommandLog Log { get; } = new();

    public SubmitCommandUseCase Submit { get; }

    public CancelCommandUseCase Cancel { get; }

    public HandleCommandResultUseCase HandleResult { get; }

    public FailWorkerCommandsUseCase FailWorker { get; }

    public RegisterWorkerUseCase Register { get; }

    public ProcessHeartbeatUseCase Heartbeat { get; }

    public async Task<WorkerNode> AddOnlineWorkerAsync(string name, double cpu, int active = 0, int maxParallel = 2)
    {
        var worker = TestData.OnlineWorker(name, cpu, 100, 1000, active, maxParallel, Time.UtcNow);
        await Workers.UpsertAsync(worker);
        return worker;
    }
}
