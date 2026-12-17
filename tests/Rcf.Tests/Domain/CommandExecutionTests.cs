using Rcf.Domain.Commands;

namespace Rcf.Tests.Domain;

public class CommandExecutionTests
{
    private static readonly DateTimeOffset Now = TestData.Start;

    [Fact]
    public void Create_TrimsTextAndSetsReceivedStatus()
    {
        var command = CommandExecution.Create("  dir  ", TimeSpan.FromSeconds(5), "client-1", Now);

        Assert.NotEqual(Guid.Empty, command.Id);
        Assert.Equal("dir", command.CommandText);
        Assert.Equal(CommandStatus.Received, command.Status);
        Assert.Equal(TimeSpan.FromSeconds(5), command.Timeout);
        Assert.Equal("client-1", command.ClientId);
        Assert.Equal(Now, command.CreatedAtUtc);
        Assert.Null(command.WorkerId);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_EmptyText_Throws(string text)
    {
        Assert.Throws<ArgumentException>(() => CommandExecution.Create(text, null, null, Now));
    }

    [Fact]
    public void Create_GeneratesUniqueIdentifiers()
    {
        var first = CommandExecution.Create("echo 1", null, null, Now);
        var second = CommandExecution.Create("echo 1", null, null, Now);

        Assert.NotEqual(first.Id, second.Id);
    }

    [Fact]
    public void FullLifecycle_ReachesCompletedWithOutput()
    {
        var workerId = Guid.NewGuid();
        var command = CommandExecution.Create("echo hi", null, "c", Now);

        command.MarkDispatched(workerId, Now.AddSeconds(1));
        Assert.Equal(CommandStatus.Dispatched, command.Status);
        Assert.Equal(workerId, command.WorkerId);
        Assert.Equal(Now.AddSeconds(1), command.DispatchedAtUtc);

        command.MarkRunning(Now.AddSeconds(2));
        Assert.Equal(CommandStatus.Running, command.Status);
        Assert.Equal(Now.AddSeconds(2), command.StartedAtUtc);

        command.Complete(0, "hi", "", Now.AddSeconds(3));
        Assert.Equal(CommandStatus.Completed, command.Status);
        Assert.Equal(0, command.ExitCode);
        Assert.Equal("hi", command.StdOut);
        Assert.Equal(string.Empty, command.StdErr);
        Assert.Equal(Now.AddSeconds(3), command.FinishedAtUtc);
    }

    [Fact]
    public void Fail_StoresErrorAndStatus()
    {
        var command = CommandExecution.Create("bad", null, null, Now);

        command.Fail("ошибка", Now.AddSeconds(1));

        Assert.Equal(CommandStatus.Failed, command.Status);
        Assert.Equal("ошибка", command.Error);
        Assert.Equal(Now.AddSeconds(1), command.FinishedAtUtc);
    }

    [Fact]
    public void MarkTimeout_SetsTimeoutStatusAndMessage()
    {
        var command = CommandExecution.Create("sleep", null, null, Now);

        command.MarkTimeout(Now.AddSeconds(30));

        Assert.Equal(CommandStatus.Timeout, command.Status);
        Assert.Equal("Команда завершилась по таймауту.", command.Error);
    }

    [Fact]
    public void MarkWorkerLost_SetsWorkerLostStatusAndMessage()
    {
        var command = CommandExecution.Create("sleep", null, null, Now);

        command.MarkWorkerLost(Now.AddSeconds(30));

        Assert.Equal(CommandStatus.WorkerLost, command.Status);
        Assert.Equal("Соединение с исполнителем было потеряно.", command.Error);
    }

    [Fact]
    public void MarkCancelled_SetsCancelledStatus()
    {
        var command = CommandExecution.Create("sleep", null, null, Now);

        command.RequestCancellation();
        command.MarkCancelled(Now.AddSeconds(1));

        Assert.True(command.IsCancellationRequested);
        Assert.Equal(CommandStatus.Cancelled, command.Status);
        Assert.Equal(Now.AddSeconds(1), command.FinishedAtUtc);
    }

    [Fact]
    public void TerminalState_IgnoresFurtherTransitions()
    {
        var command = CommandExecution.Create("echo", null, null, Now);
        command.Complete(0, "ok", "", Now.AddSeconds(1));

        command.Fail("late", Now.AddSeconds(2));
        command.MarkCancelled(Now.AddSeconds(3));
        command.MarkTimeout(Now.AddSeconds(4));
        command.MarkWorkerLost(Now.AddSeconds(5));
        command.MarkRunning(Now.AddSeconds(6));
        command.MarkDispatched(Guid.NewGuid(), Now.AddSeconds(7));

        Assert.Equal(CommandStatus.Completed, command.Status);
        Assert.Equal("ok", command.StdOut);
        Assert.Null(command.Error);
        Assert.Null(command.WorkerId);
        Assert.Equal(Now.AddSeconds(1), command.FinishedAtUtc);
    }
}
