using System;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Text;
using Rcf.Infrastructure.Client;

namespace Rcf.Client.Wpf.ViewModels;

/// <summary>
/// Модель строки команды в списке.
/// </summary>
public sealed class CommandItemViewModel : INotifyPropertyChanged
{
    private Guid _commandId;
    private string _commandText = string.Empty;
    private string _status = string.Empty;
    private Guid? _workerId;
    private int? _exitCode;
    private string _stdOut = string.Empty;
    private string _stdErr = string.Empty;
    private string? _error;
    private DateTimeOffset? _startedAtUtc;
    private DateTimeOffset? _finishedAtUtc;

    public Guid CommandId
    {
        get => _commandId;
        set
        {
            if (_commandId == value)
                return;

            _commandId = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(ShortId));
        }
    }

    public string CommandText
    {
        get => _commandText;
        set => SetField(ref _commandText, value ?? string.Empty);
    }

    public string Status
    {
        get => _status;
        set => SetField(ref _status, value ?? string.Empty);
    }

    public Guid? WorkerId
    {
        get => _workerId;
        set
        {
            if (_workerId == value)
                return;

            _workerId = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(WorkerShort));
        }
    }

    public int? ExitCode
    {
        get => _exitCode;
        set => SetField(ref _exitCode, value);
    }

    public string StdOut
    {
        get => _stdOut;
        set
        {
            if (SetField(ref _stdOut, value ?? string.Empty))
                OnPropertyChanged(nameof(Output));
        }
    }

    public string StdErr
    {
        get => _stdErr;
        set
        {
            if (SetField(ref _stdErr, value ?? string.Empty))
                OnPropertyChanged(nameof(Output));
        }
    }

    public string? Error
    {
        get => _error;
        set
        {
            if (SetField(ref _error, value))
                OnPropertyChanged(nameof(Output));
        }
    }

    public DateTimeOffset? StartedAtUtc
    {
        get => _startedAtUtc;
        set
        {
            if (SetField(ref _startedAtUtc, value))
                OnPropertyChanged(nameof(Duration));
        }
    }

    public DateTimeOffset? FinishedAtUtc
    {
        get => _finishedAtUtc;
        set
        {
            if (SetField(ref _finishedAtUtc, value))
                OnPropertyChanged(nameof(Duration));
        }
    }

    public string ShortId
    {
        get
        {
            if (CommandId == Guid.Empty)
                return "-";

            return CommandId.ToString()[..8];
        }
    }

    public string WorkerShort
    {
        get
        {
            if (WorkerId is null)
                return "-";

            return WorkerId.Value.ToString()[..8];
        }
    }

    public string Duration
    {
        get
        {
            if (StartedAtUtc is null)
                return "-";

            var end = FinishedAtUtc ?? DateTimeOffset.UtcNow;
            var duration = end - StartedAtUtc.Value;

            return duration.ToString(@"hh\:mm\:ss");
        }
    }

    public string Output
    {
        get
        {
            var builder = new StringBuilder();

            if (!string.IsNullOrWhiteSpace(StdOut))
            {
                builder.AppendLine("STDOUT:");
                builder.AppendLine(StdOut);
            }

            if (!string.IsNullOrWhiteSpace(StdErr))
            {
                builder.AppendLine("STDERR:");
                builder.AppendLine(StdErr);
            }

            if (!string.IsNullOrWhiteSpace(Error))
            {
                builder.AppendLine("ERROR:");
                builder.AppendLine(Error);
            }

            if (builder.Length == 0)
                return "Нет вывода.";

            return builder.ToString();
        }
    }

    public void UpdateFromResult(CommandResultEventArgs result)
    {
        CommandId = result.CommandId;
        Status = result.Status;
        ExitCode = result.ExitCode;
        StdOut = result.StdOut ?? string.Empty;
        StdErr = result.StdErr ?? string.Empty;
        Error = result.Error;
        StartedAtUtc = result.StartedAtUtc;
        FinishedAtUtc = result.FinishedAtUtc;
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }

    private bool SetField<T>(
        ref T field,
        T value,
        [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
            return false;

        field = value;
        OnPropertyChanged(propertyName);
        return true;
    }
}