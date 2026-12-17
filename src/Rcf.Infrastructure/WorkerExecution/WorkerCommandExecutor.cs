using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using Rcf.Domain.Commands;

namespace Rcf.Infrastructure.WorkerExecution;

/// <summary>
/// Исполнитель команд через процесс операционной системы.
/// </summary>
public sealed class WorkerCommandExecutor
{
    private const int MaxOutputLength = 1_000_000;

    private readonly ConcurrentDictionary<Guid, CancellationTokenSource> _activeCommands = new();

    public int ActiveCount => _activeCommands.Count;

    public bool Cancel(Guid commandId)
    {
        if (!_activeCommands.TryGetValue(commandId, out var cts))
            return false;

        try
        {
            cts.Cancel();
            return true;
        }
        catch (ObjectDisposedException)
        {
            return false;
        }
    }

    public async Task<WorkerCommandResult> ExecuteAsync(
        Guid commandId,
        string commandText,
        int? timeoutMs,
        CancellationToken shutdownCt = default)
    {
        var startedAtUtc = DateTimeOffset.UtcNow;

        using var manualCts = new CancellationTokenSource();

        if (!_activeCommands.TryAdd(commandId, manualCts))
        {
            return new WorkerCommandResult(
                commandId,
                CommandStatus.Failed,
                null,
                string.Empty,
                string.Empty,
                "Команда с таким идентификатором уже выполняется.",
                startedAtUtc,
                DateTimeOffset.UtcNow);
        }

        try
        {
            return await ExecuteInternalAsync(
                commandId,
                commandText,
                timeoutMs,
                manualCts,
                shutdownCt,
                startedAtUtc).ConfigureAwait(false);
        }
        finally
        {
            _activeCommands.TryRemove(commandId, out _);
        }
    }

    private async Task<WorkerCommandResult> ExecuteInternalAsync(
        Guid commandId,
        string commandText,
        int? timeoutMs,
        CancellationTokenSource manualCts,
        CancellationToken shutdownCt,
        DateTimeOffset startedAtUtc)
    {
        using var timeoutCts = timeoutMs.HasValue && timeoutMs.Value > 0
            ? new CancellationTokenSource(TimeSpan.FromMilliseconds(timeoutMs.Value))
            : new CancellationTokenSource();

        using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(
            manualCts.Token,
            timeoutCts.Token,
            shutdownCt);

        var startInfo = CreateProcessStartInfo(commandText);

        using var process = new Process
        {
            StartInfo = startInfo
        };

        try
        {
            process.Start();
        }
        catch (Exception ex)
        {
            return new WorkerCommandResult(
                commandId,
                CommandStatus.Failed,
                null,
                string.Empty,
                string.Empty,
                $"Не удалось запустить процесс: {ex.Message}",
                startedAtUtc,
                DateTimeOffset.UtcNow);
        }

        using var killRegistration = linkedCts.Token.Register(() =>
        {
            try
            {
                if (!process.HasExited)
                {
                    process.Kill(entireProcessTree: true);
                }
            }
            catch
            {
                // ignore
            }
        });

        try
        {
            var stdoutTask = process.StandardOutput.ReadToEndAsync();
            var stderrTask = process.StandardError.ReadToEndAsync();

            await process.WaitForExitAsync(linkedCts.Token).ConfigureAwait(false);

            var stdout = Truncate(await stdoutTask.ConfigureAwait(false));
            var stderr = Truncate(await stderrTask.ConfigureAwait(false));

            return new WorkerCommandResult(
                commandId,
                CommandStatus.Completed,
                process.ExitCode,
                stdout,
                stderr,
                null,
                startedAtUtc,
                DateTimeOffset.UtcNow);
        }
        catch (OperationCanceledException)
        {
            var finishedAtUtc = DateTimeOffset.UtcNow;

            if (manualCts.IsCancellationRequested)
            {
                return new WorkerCommandResult(
                    commandId,
                    CommandStatus.Cancelled,
                    null,
                    string.Empty,
                    string.Empty,
                    "Команда была отменена.",
                    startedAtUtc,
                    finishedAtUtc);
            }

            if (timeoutMs.HasValue && timeoutMs.Value > 0 && timeoutCts.IsCancellationRequested)
            {
                return new WorkerCommandResult(
                    commandId,
                    CommandStatus.Timeout,
                    null,
                    string.Empty,
                    string.Empty,
                    "Команда превысила таймаут.",
                    startedAtUtc,
                    finishedAtUtc);
            }

            return new WorkerCommandResult(
                commandId,
                CommandStatus.Cancelled,
                null,
                string.Empty,
                string.Empty,
                "Выполнение команды было остановлено.",
                startedAtUtc,
                finishedAtUtc);
        }
        catch (Exception ex)
        {
            return new WorkerCommandResult(
                commandId,
                CommandStatus.Failed,
                null,
                string.Empty,
                string.Empty,
                $"Ошибка выполнения команды: {ex.Message}",
                startedAtUtc,
                DateTimeOffset.UtcNow);
        }
    }

    private static ProcessStartInfo CreateProcessStartInfo(string commandText)
    {
        var startInfo = new ProcessStartInfo
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };

        if (OperatingSystem.IsWindows())
        {
            startInfo.FileName = "cmd.exe";
            startInfo.ArgumentList.Add("/c");
            startInfo.ArgumentList.Add(commandText);
        }
        else
        {
            startInfo.FileName = "/bin/sh";
            startInfo.ArgumentList.Add("-c");
            startInfo.ArgumentList.Add(commandText);
        }

        return startInfo;
    }

    private static string Truncate(string? value)
    {
        if (string.IsNullOrEmpty(value))
            return string.Empty;

        if (value.Length <= MaxOutputLength)
            return value;

        return value[..MaxOutputLength];
    }
}