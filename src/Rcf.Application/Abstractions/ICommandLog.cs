using Rcf.Domain.Commands;

namespace Rcf.Application.Abstractions;

/// <summary>
/// Порт для записи журнала команд.
/// </summary>
public interface ICommandLog
{
    Task WriteAsync(CommandExecution command, CancellationToken ct = default);
}