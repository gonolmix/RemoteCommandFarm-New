using Rcf.Domain.Commands;

namespace Rcf.Application.Abstractions;

/// <summary>
/// Порт для хранения команд.
/// </summary>
public interface IActiveCommandStore
{
    Task AddAsync(CommandExecution command, CancellationToken ct = default);

    Task<CommandExecution?> GetByIdAsync(Guid commandId, CancellationToken ct = default);

    Task UpdateAsync(CommandExecution command, CancellationToken ct = default);

    Task<IReadOnlyCollection<CommandExecution>> GetActiveByWorkerAsync(
        Guid workerId,
        CancellationToken ct = default);
}