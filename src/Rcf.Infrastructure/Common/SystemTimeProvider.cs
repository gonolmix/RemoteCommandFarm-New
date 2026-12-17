using Rcf.Application.Abstractions;

namespace Rcf.Infrastructure.Common;

/// <summary>
/// Реальный источник системного времени.
/// </summary>
public sealed class SystemTimeProvider : ITimeProvider
{
    public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;
}