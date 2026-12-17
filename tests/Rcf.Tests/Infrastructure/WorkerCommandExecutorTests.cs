using Rcf.Domain.Commands;
using Rcf.Infrastructure.WorkerExecution;

namespace Rcf.Tests.Infrastructure;

public class WorkerCommandExecutorTests
{
    private static string LongCommand(int seconds)
    {
        return OperatingSystem.IsWindows()
            ? $"ping -n {seconds + 1} 127.0.0.1 > nul"
            : $"sleep {seconds}";
    }

    [Fact]
    public async Task ExecuteAsync_EchoCommand_ReturnsOutput()
    {
        var executor = new WorkerCommandExecutor();
        var commandId = Guid.NewGuid();

        var result = await executor.ExecuteAsync(commandId, "echo rcf-test", 10_000);

        Assert.Equal(commandId, result.CommandId);
        Assert.Equal(CommandStatus.Completed, result.Status);
        Assert.Equal(0, result.ExitCode);
        Assert.Contains("rcf-test", result.StdOut);
        Assert.Null(result.Error);
        Assert.True(result.FinishedAtUtc >= result.StartedAtUtc);
        Assert.Equal(0, executor.ActiveCount);
    }

    [Fact]
    public async Task ExecuteAsync_NonZeroExitCode_IsReturned()
    {
        var executor = new WorkerCommandExecutor();

        var result = await executor.ExecuteAsync(Guid.NewGuid(), "exit 3", 10_000);

        Assert.Equal(CommandStatus.Completed, result.Status);
        Assert.Equal(3, result.ExitCode);
    }

    [Fact]
    public async Task ExecuteAsync_StdErr_IsCaptured()
    {
        var executor = new WorkerCommandExecutor();

        var result = await executor.ExecuteAsync(Guid.NewGuid(), "echo rcf-error 1>&2", 10_000);

        Assert.Contains("rcf-error", result.StdErr);
    }

    [Fact]
    public async Task ExecuteAsync_LongCommand_StopsByTimeout()
    {
        var executor = new WorkerCommandExecutor();

        var result = await executor.ExecuteAsync(Guid.NewGuid(), LongCommand(10), 500);

        Assert.Equal(CommandStatus.Timeout, result.Status);
        Assert.Equal("Команда превысила таймаут.", result.Error);
        Assert.True(result.FinishedAtUtc - result.StartedAtUtc < TimeSpan.FromSeconds(8));
    }

    [Fact]
    public async Task Cancel_RunningCommand_ReturnsCancelled()
    {
        var executor = new WorkerCommandExecutor();
        var commandId = Guid.NewGuid();

        var task = executor.ExecuteAsync(commandId, LongCommand(10), 30_000);
        await WaitUntilAsync(() => executor.ActiveCount == 1);
        await Task.Delay(200);
        var accepted = executor.Cancel(commandId);
        var result = await task;

        Assert.True(accepted);
        Assert.Equal(CommandStatus.Cancelled, result.Status);
        Assert.Equal("Команда была отменена.", result.Error);
        Assert.Equal(0, executor.ActiveCount);
    }

    [Fact]
    public async Task ExecuteAsync_ShutdownToken_StopsCommand()
    {
        var executor = new WorkerCommandExecutor();
        using var shutdown = new CancellationTokenSource(500);

        var result = await executor.ExecuteAsync(Guid.NewGuid(), LongCommand(10), 30_000, shutdown.Token);

        Assert.Equal(CommandStatus.Cancelled, result.Status);
        Assert.Equal("Выполнение команды было остановлено.", result.Error);
    }

    [Fact]
    public async Task ExecuteAsync_DuplicateId_IsRejected()
    {
        var executor = new WorkerCommandExecutor();
        var commandId = Guid.NewGuid();
        var first = executor.ExecuteAsync(commandId, LongCommand(10), 30_000);
        await WaitUntilAsync(() => executor.ActiveCount == 1);

        var second = await executor.ExecuteAsync(commandId, "echo x", 10_000);
        executor.Cancel(commandId);
        await first;

        Assert.Equal(CommandStatus.Failed, second.Status);
        Assert.Equal("Команда с таким идентификатором уже выполняется.", second.Error);
    }

    [Fact]
    public void Cancel_UnknownCommand_ReturnsFalse()
    {
        var executor = new WorkerCommandExecutor();

        Assert.False(executor.Cancel(Guid.NewGuid()));
    }

    [Fact]
    public async Task ExecuteAsync_ParallelCommands_AreCounted()
    {
        var executor = new WorkerCommandExecutor();
        var firstId = Guid.NewGuid();
        var secondId = Guid.NewGuid();

        var first = executor.ExecuteAsync(firstId, LongCommand(10), 30_000);
        var second = executor.ExecuteAsync(secondId, LongCommand(10), 30_000);
        await WaitUntilAsync(() => executor.ActiveCount == 2);
        executor.Cancel(firstId);
        executor.Cancel(secondId);
        await Task.WhenAll(first, second);

        Assert.Equal(0, executor.ActiveCount);
    }

    [Fact]
    public void MetricsProvider_ReturnsReasonableValues()
    {
        using var metrics = new WorkerMetricsProvider();

        var cpu = metrics.GetCpuPercent();

        Assert.InRange(cpu, 0, 100);
        Assert.True(metrics.GetRamUsedMb() > 0);
        Assert.True(metrics.GetRamTotalMb() > 0);
    }

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (!condition())
        {
            if (DateTime.UtcNow > deadline)
                throw new TimeoutException("Условие не выполнено за отведённое время.");
            await Task.Delay(20);
        }
    }
}
