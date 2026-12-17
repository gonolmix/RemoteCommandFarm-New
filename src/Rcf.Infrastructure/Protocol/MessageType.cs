namespace Rcf.Infrastructure.Protocol;

/// <summary>
/// Типы сообщений сетевого протокола.
/// </summary>
public enum MessageType
{
    Unknown = 0,

    ErrorResponse = 1,

    PingRequest = 2,
    PingResponse = 3,

    ExecuteCommandRequest = 10,
    CommandAccepted = 11,
    CommandResult = 12,
    CancelCommandRequest = 13,
    CancelCommandResponse = 14,

    WorkerRegisterRequest = 20,
    WorkerRegisterResponse = 21,

    WorkerExecuteCommandRequest = 22,
    WorkerCommandResult = 23,

    WorkerCancelCommandRequest = 24,
    WorkerCancelCommandResponse = 25,

    GetWorkersRequest = 30,
    WorkersListResponse = 31
}