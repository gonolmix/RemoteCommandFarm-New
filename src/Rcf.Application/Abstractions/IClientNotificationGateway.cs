using Rcf.Application.Dto.CommandDtos;

namespace Rcf.Application.Abstractions;

/// <summary>
/// Порт для отправки уведомлений и результатов клиенту.
/// </summary>
public interface IClientNotificationGateway
{
    Task SendCommandAcceptedAsync(
        string clientId,
        Guid commandId,
        Guid? workerId,
        CancellationToken ct = default);

    Task SendCommandResultAsync(
        string clientId,
        CommandResultDto result,
        CancellationToken ct = default);

    Task SendCancelResponseAsync(
        string clientId,
        Guid commandId,
        bool success,
        string? message,
        CancellationToken ct = default);

    Task SendErrorAsync(
        string clientId,
        string message,
        CancellationToken ct = default);
}