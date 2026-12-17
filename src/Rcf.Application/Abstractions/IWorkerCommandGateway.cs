using Rcf.Domain.Commands;

namespace Rcf.Application.Abstractions;

/// <summary>
/// Порт для отправки команд исполнителю.
/// </summary>
public interface IWorkerCommandGateway
{
    Task SendExecuteAsync(
        Guid workerId,
        CommandExecution command,
        CancellationToken ct = default);

    Task SendCancelAsync(
        Guid workerId,
        Guid commandId,
        CancellationToken ct = default);
}