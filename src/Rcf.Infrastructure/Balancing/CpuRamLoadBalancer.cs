using System;
using System.Collections.Generic;
using Rcf.Application.Abstractions;
using Rcf.Domain.Workers;

namespace Rcf.Infrastructure.Balancing;

/// <summary>
/// Балансировщик нагрузки на основе CPU, RAM и количества активных команд.
/// </summary>
public sealed class CpuRamLoadBalancer : ILoadBalancer
{
    public WorkerNode? SelectWorker(
        IReadOnlyCollection<WorkerNode> workers,
        DateTimeOffset now,
        TimeSpan heartbeatTtl)
    {
        if (workers is null)
            throw new ArgumentNullException(nameof(workers));

        WorkerNode? bestWorker = null;
        var bestScore = double.MaxValue;

        foreach (var worker in workers)
        {
            if (!worker.CanAcceptCommands(now, heartbeatTtl))
                continue;

            var score = worker.GetLoadScore();

            if (score < bestScore)
            {
                bestScore = score;
                bestWorker = worker;
            }
        }

        return bestWorker;
    }
}