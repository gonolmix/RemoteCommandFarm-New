using System;
using System.IO;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Rcf.Application.Abstractions;
using Rcf.Domain.Commands;

namespace Rcf.Infrastructure.Logging;

/// <summary>
/// Файловый журнал команд в формате JSON Lines.
/// </summary>
public sealed class JsonlCommandLog : ICommandLog, IDisposable
{
    private readonly string _filePath;
    private readonly SemaphoreSlim _mutex = new(1, 1);

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = false,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public JsonlCommandLog(string filePath = "logs/commands.jsonl")
    {
        _filePath = Path.GetFullPath(filePath);

        var directory = Path.GetDirectoryName(_filePath);

        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }
    }

    public async Task WriteAsync(
        CommandExecution command,
        CancellationToken ct = default)
    {
        if (command is null)
            throw new ArgumentNullException(nameof(command));

        var entry = new
        {
            commandId = command.Id,
            commandText = command.CommandText,
            clientId = command.ClientId,
            workerId = command.WorkerId,
            status = command.Status.ToString(),
            receivedAtUtc = command.CreatedAtUtc,
            dispatchedAtUtc = command.DispatchedAtUtc,
            startedAtUtc = command.StartedAtUtc,
            finishedAtUtc = command.FinishedAtUtc,
            exitCode = command.ExitCode,
            stdout = command.StdOut,
            stderr = command.StdErr,
            error = command.Error
        };

        var json = JsonSerializer.Serialize(entry, SerializerOptions);

        await _mutex.WaitAsync(ct).ConfigureAwait(false);

        try
        {
            await File.AppendAllTextAsync(
                _filePath,
                json + Environment.NewLine,
                ct).ConfigureAwait(false);
        }
        finally
        {
            _mutex.Release();
        }
    }

    public void Dispose()
    {
        _mutex.Dispose();
    }
}