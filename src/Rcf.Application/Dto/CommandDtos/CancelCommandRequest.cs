using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Rcf.Application.Dto.CommandDtos
{
    /// <summary>
    /// Запрос на отмену команды.
    /// </summary>
    public sealed record CancelCommandRequest(
        Guid CommandId,
        string? ClientId);
}
