using System;
using System.Diagnostics;

namespace Rcf.Infrastructure.WorkerExecution;

/// <summary>
/// Поставщик базовых метрик нагрузки исполнителя.
/// </summary>
public sealed class WorkerMetricsProvider : IDisposable
{
    private readonly Process _process = Process.GetCurrentProcess();

    private readonly object _lock = new();

    private TimeSpan _lastCpu;
    private DateTimeOffset _lastSampleAtUtc;

    public WorkerMetricsProvider()
    {
        _lastCpu = _process.TotalProcessorTime;
        _lastSampleAtUtc = DateTimeOffset.UtcNow;
    }

    public double GetCpuPercent()
    {
        lock (_lock)
        {
            try
            {
                _process.Refresh();

                var currentCpu = _process.TotalProcessorTime;
                var nowUtc = DateTimeOffset.UtcNow;

                var elapsed = nowUtc - _lastSampleAtUtc;

                if (elapsed <= TimeSpan.Zero)
                {
                    return 0;
                }

                var cpuUsed = currentCpu - _lastCpu;

                var percent =
                    cpuUsed.TotalMilliseconds /
                    (Environment.ProcessorCount * elapsed.TotalMilliseconds) *
                    100.0;

                _lastCpu = currentCpu;
                _lastSampleAtUtc = nowUtc;

                return Math.Clamp(percent, 0, 100);
            }
            catch
            {
                return 0;
            }
        }
    }

    public double GetRamUsedMb()
    {
        try
        {
            return _process.WorkingSet64 / 1024.0 / 1024.0;
        }
        catch
        {
            return 0;
        }
    }

    public double GetRamTotalMb()
    {
        try
        {
            var totalBytes = GC.GetGCMemoryInfo().TotalAvailableMemoryBytes;

            return totalBytes / 1024.0 / 1024.0;
        }
        catch
        {
            return 0;
        }
    }

    public void Dispose()
    {
        try
        {
            _process.Dispose();
        }
        catch
        {
            // ignore
        }
    }
}