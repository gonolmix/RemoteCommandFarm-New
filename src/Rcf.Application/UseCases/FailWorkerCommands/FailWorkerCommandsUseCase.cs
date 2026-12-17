using Rcf.Application.Abstractions;
using Rcf.Application.Dto;
using Rcf.Application.Dto.CommandDtos;
using Rcf.Domain.Commands;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace Rcf.Application.UseCases.FailWorkerCommands;

/// <summary>
/// Сценарий завершения активных команд пропавшего исполнителя.
/// </summary>
public sealed class FailWorkerCommandsUseCase
{
    private readonly ITimeProvider _timeProvider;
    private readonly IActiveCommandStore _commandStore;
    private readonly IClientNotificationGateway _clientGateway;
    private readonly ICommandLog _commandLog;

    public FailWorkerCommandsUseCase(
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
        Guid workerId,
        string reason,
        CommandStatus status,
        CancellationToken ct = default)
    {
        if (workerId == Guid.Empty)
            return;

        if (status is not (CommandStatus.Failed
            or CommandStatus.WorkerLost
            or CommandStatus.Timeout
            or CommandStatus.Cancelled))
        {
            status = CommandStatus.Failed;
        }

        var activeCommands = await _commandStore.GetActiveByWorkerAsync(workerId, ct).ConfigureAwait(false);

        foreach (var command in activeCommands)
        {
            if (IsTerminal(command.Status))
                continue;

            var nowUtc = _timeProvider.UtcNow;

            switch (status)
            {
                case CommandStatus.WorkerLost:
                    command.MarkWorkerLost(nowUtc);
                    break;

                case CommandStatus.Timeout:
                    command.MarkTimeout(nowUtc);
                    break;

                case CommandStatus.Cancelled:
                    command.MarkCancelled(nowUtc);
                    break;

                default:
                    command.Fail(reason, nowUtc, CommandStatus.Failed);
                    break;
            }

            await _commandStore.UpdateAsync(command, ct).ConfigureAwait(false);
            await _commandLog.WriteAsync(command, ct).ConfigureAwait(false);

            if (!string.IsNullOrWhiteSpace(command.ClientId))
            {
                var resultDto = ToDto(command);

                await _clientGateway.SendCommandResultAsync(
                    command.ClientId,
                    resultDto,
                    ct).ConfigureAwait(false);
            }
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

    private static CommandResultDto ToDto(CommandExecution command)
    {
        return new CommandResultDto(
            command.Id,
            command.Status,
            command.ExitCode,
            command.StdOut ?? string.Empty,
            command.StdErr ?? string.Empty,
            command.Error,
            command.StartedAtUtc,
            command.FinishedAtUtc);
    }
}