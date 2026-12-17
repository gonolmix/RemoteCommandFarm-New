using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Rcf.Application.Abstractions;
using Rcf.Domain.Commands;

namespace Rcf.Infrastructure.Commands;

/// <summary>
/// Хранилище команд в оперативной памяти.
/// </summary>
public sealed class InMemoryActiveCommandStore : IActiveCommandStore
{
    private readonly ConcurrentDictionary<Guid, CommandExecution> _commands = new();

    public Task AddAsync(
        CommandExecution command,
        CancellationToken ct = default)
    {
        if (command is null)
            throw new ArgumentNullException(nameof(command));

        _commands.AddOrUpdate(
            command.Id,
            command,
            (_, existingCommand) => command);

        return Task.CompletedTask;
    }

    public Task<CommandExecution?> GetByIdAsync(
        Guid commandId,
        CancellationToken ct = default)
    {
        _commands.TryGetValue(commandId, out var command);

        return Task.FromResult(command);
    }

    public Task UpdateAsync(
        CommandExecution command,
        CancellationToken ct = default)
    {
        if (command is null)
            throw new ArgumentNullException(nameof(command));

        _commands.AddOrUpdate(
            command.Id,
            command,
            (_, existingCommand) => command);

        return Task.CompletedTask;
    }

    public Task<IReadOnlyCollection<CommandExecution>> GetActiveByWorkerAsync(
        Guid workerId,
        CancellationToken ct = default)
    {
        var activeCommands = _commands.Values
            .Where(command => command.WorkerId == workerId && IsActive(command))
            .ToList();

        return Task.FromResult<IReadOnlyCollection<CommandExecution>>(activeCommands);
    }

    private static bool IsActive(CommandExecution command)
    {
        return command.Status is CommandStatus.Received
            or CommandStatus.Queued
            or CommandStatus.Dispatched
            or CommandStatus.Running;
    }
}