using Rcf.Application.Abstractions;
using Rcf.Application.Dto;
using Rcf.Application.Dto.CommandDtos;
using Rcf.Domain.Commands;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace Rcf.Application.UseCases.SubmitCommand;

/// <summary>
/// Сценарий приёма новой команды от клиента и её передачи исполнителю.
/// </summary>
public sealed class SubmitCommandUseCase
{
    private static readonly TimeSpan DefaultHeartbeatTtl = TimeSpan.FromSeconds(15);

    private readonly ITimeProvider _timeProvider;
    private readonly IActiveCommandStore _commandStore;
    private readonly IWorkerDirectory _workerDirectory;
    private readonly ILoadBalancer _loadBalancer;
    private readonly IWorkerCommandGateway _workerGateway;
    private readonly IClientNotificationGateway _clientGateway;
    private readonly ICommandLog _commandLog;

    public SubmitCommandUseCase(
        ITimeProvider timeProvider,
        IActiveCommandStore commandStore,
        IWorkerDirectory workerDirectory,
        ILoadBalancer loadBalancer,
        IWorkerCommandGateway workerGateway,
        IClientNotificationGateway clientGateway,
        ICommandLog commandLog)
    {
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
        _commandStore = commandStore ?? throw new ArgumentNullException(nameof(commandStore));
        _workerDirectory = workerDirectory ?? throw new ArgumentNullException(nameof(workerDirectory));
        _loadBalancer = loadBalancer ?? throw new ArgumentNullException(nameof(loadBalancer));
        _workerGateway = workerGateway ?? throw new ArgumentNullException(nameof(workerGateway));
        _clientGateway = clientGateway ?? throw new ArgumentNullException(nameof(clientGateway));
        _commandLog = commandLog ?? throw new ArgumentNullException(nameof(commandLog));
    }

    public async Task<SubmitCommandResult> ExecuteAsync(
        SubmitCommandRequest request,
        CancellationToken ct = default)
    {
        if (request is null)
            throw new ArgumentNullException(nameof(request));

        if (string.IsNullOrWhiteSpace(request.CommandText))
        {
            return new SubmitCommandResult(
                false,
                null,
                null,
                "Текст команды не может быть пустым.");
        }

        var now = _timeProvider.UtcNow;

        var command = CommandExecution.Create(
            request.CommandText,
            request.Timeout,
            request.ClientId,
            now);

        await _commandStore.AddAsync(command, ct);

        var workers = await _workerDirectory.GetAllAsync(ct);

        var worker = _loadBalancer.SelectWorker(
            workers,
            now,
            DefaultHeartbeatTtl);

        if (worker is null)
        {
            command.Fail(
                "Нет доступных исполнителей.",
                _timeProvider.UtcNow);

            await _commandStore.UpdateAsync(command, ct);
            await _commandLog.WriteAsync(command, ct);

            return new SubmitCommandResult(
                false,
                command.Id,
                null,
                "Нет доступных исполнителей.");
        }

        command.MarkDispatched(
            worker.Id,
            _timeProvider.UtcNow);

        await _commandStore.UpdateAsync(command, ct);

        try
        {
            await _workerGateway.SendExecuteAsync(worker.Id, command, ct);
        }
        catch (Exception ex)
        {
            command.Fail(
                $"Не удалось отправить команду исполнителю: {ex.Message}",
                _timeProvider.UtcNow);

            await _commandStore.UpdateAsync(command, ct);
            await _commandLog.WriteAsync(command, ct);

            return new SubmitCommandResult(
                false,
                command.Id,
                worker.Id,
                "Не удалось отправить команду исполнителю.");
        }

        if (!string.IsNullOrWhiteSpace(request.ClientId))
        {
            await _clientGateway.SendCommandAcceptedAsync(
                request.ClientId,
                command.Id,
                worker.Id,
                ct);
        }

        return new SubmitCommandResult(
            true,
            command.Id,
            worker.Id,
            null);
    }
}