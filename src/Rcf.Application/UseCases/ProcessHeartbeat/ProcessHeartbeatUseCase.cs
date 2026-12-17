using System;
using System.Threading;
using System.Threading.Tasks;
using Rcf.Application.Abstractions;
using Rcf.Application.Dto;
using Rcf.Domain.Workers;

namespace Rcf.Application.UseCases.ProcessHeartbeat;

/// <summary>
/// Сценарий обработки heartbeat от исполнителя.
/// </summary>
public sealed class ProcessHeartbeatUseCase
{
    private readonly ITimeProvider _timeProvider;
    private readonly IWorkerDirectory _workerDirectory;

    public ProcessHeartbeatUseCase(
        ITimeProvider timeProvider,
        IWorkerDirectory workerDirectory)
    {
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
        _workerDirectory = workerDirectory ?? throw new ArgumentNullException(nameof(workerDirectory));
    }

    public async Task<ProcessHeartbeatResult> ExecuteAsync(
        ProcessHeartbeatRequest request,
        CancellationToken ct = default)
    {
        if (request is null)
            throw new ArgumentNullException(nameof(request));

        if (request.WorkerId == Guid.Empty)
        {
            return new ProcessHeartbeatResult(
                false,
                "Идентификатор исполнителя не может быть пустым.");
        }

        var worker = await _workerDirectory.GetByIdAsync(request.WorkerId, ct);

        if (worker is null)
        {
            return new ProcessHeartbeatResult(
                false,
                "Исполнитель не зарегистрирован.");
        }

        var snapshot = new HeartbeatSnapshot(
            request.WorkerId,
            request.CpuPercent,
            request.RamUsedMb,
            request.RamTotalMb,
            request.ActiveCommands,
            request.Sequence,
            request.SentAtUtc);

        var receivedAtUtc = _timeProvider.UtcNow;

        worker.UpdateHeartbeat(snapshot, receivedAtUtc);

        await _workerDirectory.UpsertAsync(worker, ct);

        return new ProcessHeartbeatResult(
            true,
            "Heartbeat обработан.");
    }
}