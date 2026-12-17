using Rcf.Application.Dto.CommandDtos;
using System;

namespace Rcf.Application.Dto;

/// <summary>
/// Запрос обработки результата команды, полученного от исполнителя.
/// </summary>
public sealed record HandleCommandResultRequest(
    Guid WorkerId,
    CommandResultDto Result);