using System;
using System.Threading;
using System.Threading.Tasks;
using Rcf.Application.Abstractions;
using Rcf.Application.Dto;
using Rcf.Domain.Workers;

namespace Rcf.Application.UseCases.RegisterWorker;

/// <summary>
/// Сценарий регистрации исполнителя.
/// </summary>
public sealed class RegisterWorkerUseCase
{
    private readonly ITimeProvider _timeProvider;
    private readonly IWorkerDirectory _workerDirectory;

    public RegisterWorkerUseCase(
        ITimeProvider timeProvider,
        IWorkerDirectory workerDirectory)
    {
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
        _workerDirectory = workerDirectory ?? throw new ArgumentNullException(nameof(workerDirectory));
    }

    public async Task<RegisterWorkerResult> ExecuteAsync(
        RegisterWorkerRequest request,
        CancellationToken ct = default)
    {
        if (request is null)
            throw new ArgumentNullException(nameof(request));

        if (request.WorkerId == Guid.Empty)
        {
            return new RegisterWorkerResult(
                false,
                "Идентификатор исполнителя не может быть пустым.");
        }

        if (string.IsNullOrWhiteSpace(request.Name))
        {
            return new RegisterWorkerResult(
                false,
                "Имя исполнителя не может быть пустым.");
        }

        if (request.MaxParallelCommands <= 0)
        {
            return new RegisterWorkerResult(
                false,
                "Максимальное количество одновременных команд должно быть больше нуля.");
        }

        var now = _timeProvider.UtcNow;

        var worker = WorkerNode.Register(
            request.WorkerId,
            request.Name,
            request.MaxParallelCommands,
            now);

        worker.SetConnected(
            isConnected: true,
            sessionId: request.SessionId,
            atUtc: now);

        await _workerDirectory.UpsertAsync(worker, ct);

        return new RegisterWorkerResult(
            true,
            "Исполнитель зарегистрирован.");
    }
}