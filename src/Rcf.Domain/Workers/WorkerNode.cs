using System;

namespace Rcf.Domain.Workers;

/// <summary>
/// Доменная сущность исполнителя.
/// </summary>
public sealed class WorkerNode
{
    public Guid Id { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public int MaxParallelCommands { get; private set; }

    public string? SessionId { get; private set; }

    public WorkerStatus Status { get; private set; }

    public bool IsConnected { get; private set; }

    public DateTimeOffset RegisteredAtUtc { get; private set; }

    public DateTimeOffset? LastStateChangeAtUtc { get; private set; }

    public DateTimeOffset? LastHeartbeatAtUtc { get; private set; }

    public double CpuPercent { get; private set; }

    public double RamUsedMb { get; private set; }

    public double RamTotalMb { get; private set; }

    public int ActiveCommands { get; private set; }

    public long LastHeartbeatSequence { get; private set; }

    private WorkerNode(
        Guid id,
        string name,
        int maxParallelCommands,
        DateTimeOffset registeredAtUtc)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Имя исполнителя не может быть пустым.", nameof(name));

        if (maxParallelCommands <= 0)
            throw new ArgumentException("Максимальное число команд должно быть больше нуля.", nameof(maxParallelCommands));

        Id = id;
        Name = name.Trim();
        MaxParallelCommands = maxParallelCommands;
        RegisteredAtUtc = registeredAtUtc;
        Status = WorkerStatus.Unknown;
        IsConnected = false;
    }

    public static WorkerNode Register(
        Guid id,
        string name,
        int maxParallelCommands,
        DateTimeOffset registeredAtUtc)
    {
        return new WorkerNode(id, name, maxParallelCommands, registeredAtUtc);
    }

    public void SetConnected(bool isConnected, string? sessionId, DateTimeOffset atUtc)
    {
        IsConnected = isConnected;
        SessionId = sessionId;
        LastStateChangeAtUtc = atUtc;

        if (!isConnected)
        {
            Status = WorkerStatus.Offline;
            return;
        }

        if (Status is WorkerStatus.Unknown or WorkerStatus.Offline)
        {
            Status = WorkerStatus.Online;
        }
    }

    public void UpdateHeartbeat(HeartbeatSnapshot heartbeat, DateTimeOffset receivedAtUtc)
    {
        if (heartbeat.WorkerId != Id)
            return;

        if (heartbeat.Sequence > 0 && heartbeat.Sequence <= LastHeartbeatSequence)
            return;

        LastHeartbeatSequence = heartbeat.Sequence;
        LastHeartbeatAtUtc = receivedAtUtc;
        CpuPercent = heartbeat.CpuPercent;
        RamUsedMb = heartbeat.RamUsedMb;
        RamTotalMb = heartbeat.RamTotalMb;
        ActiveCommands = heartbeat.ActiveCommands;

        if (IsConnected)
        {
            Status = WorkerStatus.Online;
        }
    }

    public void MarkUnreachable(DateTimeOffset atUtc)
    {
        IsConnected = false;
        Status = WorkerStatus.Offline;
        LastStateChangeAtUtc = atUtc;
    }

    public bool CanAcceptCommands(DateTimeOffset now, TimeSpan heartbeatTtl)
    {
        if (!IsConnected || Status != WorkerStatus.Online)
            return false;

        if (LastHeartbeatAtUtc is null)
            return false;

        if (now - LastHeartbeatAtUtc.Value > heartbeatTtl)
            return false;

        if (ActiveCommands >= MaxParallelCommands)
            return false;

        return true;
    }

    public double GetRamPercent()
    {
        if (RamTotalMb <= 0)
            return 0;

        return RamUsedMb / RamTotalMb * 100.0;
    }

    public double GetLoadScore()
    {
        var cpu = Math.Clamp(CpuPercent, 0, 100);
        var ram = Math.Clamp(GetRamPercent(), 0, 100);
        var activeCommandsPenalty = ActiveCommands * 10.0;

        return cpu * 0.6 + ram * 0.4 + activeCommandsPenalty;
    }
}