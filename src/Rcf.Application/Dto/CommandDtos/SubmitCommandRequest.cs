using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Rcf.Application.Dto.CommandDtos
{
    public sealed record SubmitCommandRequest(
        string CommandText,
        TimeSpan? Timeout,
        string? ClientId);
}
