using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Rcf.Application.Dto.CommandDtos
{
    /// <summary>
    /// Ответ на запрос выполнения команды.
    /// </summary>
    public sealed record SubmitCommandResult(
        bool Success,
        Guid? CommandId,
        Guid? WorkerId,
        string? ErrorMessage);
}
