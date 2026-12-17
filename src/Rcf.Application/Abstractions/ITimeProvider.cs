namespace Rcf.Application.Abstractions;

/// <summary>
/// Абстракция времени.
/// </summary>
public interface ITimeProvider
{
    DateTimeOffset UtcNow { get; }
}