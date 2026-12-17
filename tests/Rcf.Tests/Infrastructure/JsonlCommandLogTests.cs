using System.Text.Json;
using Rcf.Domain.Commands;
using Rcf.Infrastructure.Logging;

namespace Rcf.Tests.Infrastructure;

public sealed class JsonlCommandLogTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "rcf-tests-" + Guid.NewGuid().ToString("N"));

    [Fact]
    public async Task WriteAsync_AppendsOneJsonLinePerCommand()
    {
        var path = Path.Combine(_directory, "logs", "commands.jsonl");
        using var log = new JsonlCommandLog(path);
        var workerId = Guid.NewGuid();
        var completed = CommandExecution.Create("echo ok", null, "client-1", TestData.Start);
        completed.MarkDispatched(workerId, TestData.Start);
        completed.Complete(0, "ok", "", TestData.Start.AddSeconds(1));
        var failed = CommandExecution.Create("bad", null, null, TestData.Start);
        failed.Fail("ошибка", TestData.Start);

        await log.WriteAsync(completed);
        await log.WriteAsync(failed);

        var lines = await File.ReadAllLinesAsync(path);
        Assert.Equal(2, lines.Length);
        using var first = JsonDocument.Parse(lines[0]);
        Assert.Equal(completed.Id, first.RootElement.GetProperty("commandId").GetGuid());
        Assert.Equal("Completed", first.RootElement.GetProperty("status").GetString());
        Assert.Equal("echo ok", first.RootElement.GetProperty("commandText").GetString());
        Assert.Equal(workerId, first.RootElement.GetProperty("workerId").GetGuid());
        Assert.Equal(0, first.RootElement.GetProperty("exitCode").GetInt32());
        using var second = JsonDocument.Parse(lines[1]);
        Assert.Equal("Failed", second.RootElement.GetProperty("status").GetString());
        Assert.Equal("ошибка", second.RootElement.GetProperty("error").GetString());
    }

    [Fact]
    public void Constructor_CreatesMissingDirectory()
    {
        var path = Path.Combine(_directory, "nested", "deep", "log.jsonl");

        using var log = new JsonlCommandLog(path);

        Assert.True(Directory.Exists(Path.GetDirectoryName(path)));
    }

    [Fact]
    public async Task WriteAsync_ParallelWrites_KeepAllLines()
    {
        var path = Path.Combine(_directory, "parallel.jsonl");
        using var log = new JsonlCommandLog(path);

        var tasks = Enumerable.Range(0, 20)
            .Select(index => log.WriteAsync(CommandExecution.Create("cmd " + index, null, null, TestData.Start)));
        await Task.WhenAll(tasks);

        var lines = await File.ReadAllLinesAsync(path);
        Assert.Equal(20, lines.Length);
        Assert.All(lines, line => JsonDocument.Parse(line).Dispose());
    }

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, true);
        }
    }
}
