using System;
using System.Threading;
using System.Threading.Tasks;
using Rcf.Application.Abstractions;
using Rcf.Application.Dto;
using Rcf.Domain.Commands;

namespace Rcf.Application.UseCases.HandleCommandResult;

/// <summary>
/// Сценарий обработки результата команды, полученного от исполнителя.
/// </summary>
public sealed class HandleCommandResultUseCase
{
    private readonly ITimeProvider _timeProvider;
    private readonly IActiveCommandStore _commandStore;
    private readonly IClientNotificationGateway _clientGateway;
    private readonly ICommandLog _commandLog;

    public HandleCommandResultUseCase(
        ITimeProvider timeProvider,
        IActiveCommandStore commandStore,
        IClientNotificationGateway clientGateway,
        ICommandLog commandLog)
    {
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
        _commandStore = commandStore ?? throw new ArgumentNullException(nameof(commandStore));
        _clientGateway = clientGateway ?? throw new ArgumentNullException(nameof(clientGateway));
        _commandLog = commandLog ?? throw new ArgumentNullException(nameof(commandLog));
    }

    public async Task ExecuteAsync(
        HandleCommandResultRequest request,
        CancellationToken ct = default)
    {
        if (request is null)
            throw new ArgumentNullException(nameof(request));

        if (request.Result is null)
            throw new ArgumentNullException(nameof(request.Result));

        var command = await _commandStore.GetByIdAsync(request.Result.CommandId, ct);

        if (command is null)
        {
            // Команда могла быть удалена или не найдена.
            // В реальном проекте здесь можно записать предупреждение в диагностический лог.
            return;
        }

        if (command.WorkerId is null || command.WorkerId.Value != request.WorkerId)
        {
            // Результат пришёл не от того исполнителя, которому назначена команда.
            return;
        }

        if (IsTerminal(command.Status))
        {
            // Команда уже завершена. Повторный результат игнорируем.
            return;
        }

        if (request.Result.Status == CommandStatus.Running)
        {
            if (command.StartedAtUtc is null)
            {
                command.MarkRunning(request.Result.StartedAtUtc ?? _timeProvider.UtcNow);
                await _commandStore.UpdateAsync(command, ct);
            }

            return;
        }

        if (command.StartedAtUtc is null && request.Result.StartedAtUtc is not null)
        {
            command.MarkRunning(request.Result.StartedAtUtc.Value);
        }

        var finishedAtUtc = request.Result.FinishedAtUtc ?? _timeProvider.UtcNow;

        switch (request.Result.Status)
        {
            case CommandStatus.Completed:
                command.Complete(
                    request.Result.ExitCode ?? 0,
                    request.Result.StdOut ?? string.Empty,
                    request.Result.StdErr ?? string.Empty,
                    finishedAtUtc);
                break;

            case CommandStatus.Cancelled:
                command.MarkCancelled(finishedAtUtc);
                break;

            case CommandStatus.Timeout:
                command.MarkTimeout(finishedAtUtc);
                break;

            case CommandStatus.WorkerLost:
                command.MarkWorkerLost(finishedAtUtc);
                break;

            default:
                command.Fail(
                    request.Result.Error ?? "Команда завершилась с ошибкой.",
                    finishedAtUtc,
                    CommandStatus.Failed);
                break;
        }

        await _commandStore.UpdateAsync(command, ct);
        await _commandLog.WriteAsync(command, ct);

        if (!string.IsNullOrWhiteSpace(command.ClientId))
        {
            await _clientGateway.SendCommandResultAsync(
                command.ClientId,
                request.Result,
                ct);
        }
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