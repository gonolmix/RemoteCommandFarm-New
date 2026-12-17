using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Rcf.Application.Dto.CommandDtos
{
    /// <summary>
    /// Ответ на запрос отмены команды.
    /// </summary>
    public sealed record CancelCommandResult(
        bool Success,
        string? Message);
}
