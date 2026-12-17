using Rcf.Application.Abstractions;
using Rcf.Application.Dto;
using Rcf.Application.Dto.CommandDtos;
using Rcf.Domain.Commands;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace Rcf.Application.UseCases.CancelCommand;

/// <summary>
/// Сценарий отмены команды.
/// </summary>
public sealed class CancelCommandUseCase
{
    private readonly ITimeProvider _timeProvider;
    private readonly IActiveCommandStore _commandStore;
    private readonly IWorkerCommandGateway _workerGateway;
    private readonly IClientNotificationGateway _clientGateway;
    private readonly ICommandLog _commandLog;

    public CancelCommandUseCase(
        ITimeProvider timeProvider,
        IActiveCommandStore commandStore,
        IWorkerCommandGateway workerGateway,
        IClientNotificationGateway clientGateway,
        ICommandLog commandLog)
    {
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
        _commandStore = commandStore ?? throw new ArgumentNullException(nameof(commandStore));
        _workerGateway = workerGateway ?? throw new ArgumentNullException(nameof(workerGateway));
        _clientGateway = clientGateway ?? throw new ArgumentNullException(nameof(clientGateway));
        _commandLog = commandLog ?? throw new ArgumentNullException(nameof(commandLog));
    }

    public async Task<CancelCommandResult> ExecuteAsync(
        CancelCommandRequest request,
        CancellationToken ct = default)
    {
        if (request is null)
            throw new ArgumentNullException(nameof(request));

        var command = await _commandStore.GetByIdAsync(request.CommandId, ct);

        if (command is null)
        {
            var notFoundMessage = "Команда не найдена.";

            if (!string.IsNullOrWhiteSpace(request.ClientId))
            {
                await _clientGateway.SendCancelResponseAsync(
                    request.ClientId,
                    request.CommandId,
                    false,
                    notFoundMessage,
                    ct);
            }

            return new CancelCommandResult(false, notFoundMessage);
        }

        if (IsTerminal(command.Status))
        {
            var message = $"Команда уже находится в состоянии {command.Status}.";

            if (!string.IsNullOrWhiteSpace(request.ClientId))
            {
                await _clientGateway.SendCancelResponseAsync(
                    request.ClientId,
                    command.Id,
                    false,
                    message,
                    ct);
            }

            return new CancelCommandResult(false, message);
        }

        // Если команда ещё не была отправлена исполнителю, отменяем её сразу.
        if (command.WorkerId is null)
        {
            command.RequestCancellation();
            command.MarkCancelled(_timeProvider.UtcNow);

            await _commandStore.UpdateAsync(command, ct);
            await _commandLog.WriteAsync(command, ct);

            var localCancelMessage = "Команда отменена до отправки исполнителю.";

            if (!string.IsNullOrWhiteSpace(request.ClientId))
            {
                await _clientGateway.SendCancelResponseAsync(
                    request.ClientId,
                    command.Id,
                    true,
                    localCancelMessage,
                    ct);
            }

            return new CancelCommandResult(true, localCancelMessage);
        }

        // Если команда уже у исполнителя, отправляем сигнал отмены.
        command.RequestCancellation();
        await _commandStore.UpdateAsync(command, ct);

        try
        {
            await _workerGateway.SendCancelAsync(
                command.WorkerId.Value,
                command.Id,
                ct);
        }
        catch (Exception ex)
        {
            var errorMessage = $"Не удалось отправить запрос отмены исполнителю: {ex.Message}";

            if (!string.IsNullOrWhiteSpace(request.ClientId))
            {
                await _clientGateway.SendCancelResponseAsync(
                    request.ClientId,
                    command.Id,
                    false,
                    errorMessage,
                    ct);
            }

            return new CancelCommandResult(false, errorMessage);
        }

        var successMessage = "Запрос отмены отправлен исполнителю.";

        if (!string.IsNullOrWhiteSpace(request.ClientId))
        {
            await _clientGateway.SendCancelResponseAsync(
                request.ClientId,
                command.Id,
                true,
                successMessage,
                ct);
        }

        return new CancelCommandResult(true, successMessage);
    }

    private static bool IsTerminal(CommandStatus status)
    {
        return status is CommandStatus.Completed
            or CommandStatus.Failed
            or CommandStatus.Cancelled
            or CommandStatus.Timeout
            or CommandStatus.WorkerLost;
    }
}