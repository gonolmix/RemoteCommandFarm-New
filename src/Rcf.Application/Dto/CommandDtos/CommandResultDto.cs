using Rcf.Domain.Commands;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Rcf.Application.Dto.CommandDtos
{
    /// <summary>
    /// Результат выполнения команды для клиента.
    /// </summary>
    public sealed record CommandResultDto(
        Guid CommandId,
        CommandStatus Status,
        int? ExitCode,
        string StdOut,
        string StdErr,
        string? Error,
        DateTimeOffset? StartedAtUtc,
        DateTimeOffset? FinishedAtUtc);
}
