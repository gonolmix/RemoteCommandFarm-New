using Rcf.Infrastructure.Client;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;
using System.Windows.Threading;

namespace Rcf.Client.Wpf.ViewModels;

/// <summary>
/// Модель представления главного окна.
/// </summary>
public sealed class MainViewModel : INotifyPropertyChanged, IAsyncDisposable
{
    private readonly SynchronizationContext? _sync;

    private DispatcherClient? _client;

    private DispatcherTimer? _workerRefreshTimer;
    private bool _isRefreshingWorkers;
    private string _host = "127.0.0.1";
    private string _portText = "9000";
    private string _commandText = "ping 127.0.0.1";
    private string _timeoutText = "30";

    private bool _isConnected;
    private string _statusMessage = "Не подключено.";
    private string _workersStatus = string.Empty;

    private CommandItemViewModel? _selectedCommand;

    public MainViewModel()
    {
        _sync = SynchronizationContext.Current;

        ConnectCommand = new RelayCommand(
            _ => _ = ConnectAsync(),
            _ => !IsConnected);

        DisconnectCommand = new RelayCommand(
            _ => _ = DisconnectAsync(),
            _ => IsConnected);

        ExecuteCommand = new RelayCommand(
            _ => _ = RunCommandAsync(),
            _ => IsConnected);

        CancelCommand = new RelayCommand(
            _ => _ = CancelSelectedAsync(),
            _ => IsConnected && SelectedCommand is not null && SelectedCommand.CommandId != Guid.Empty);

        RefreshWorkersCommand = new RelayCommand(
            _ => _ = RefreshWorkersAsync(),
            _ => IsConnected);
    }

    public ObservableCollection<CommandItemViewModel> Commands { get; } = new();
    public ObservableCollection<WorkerItemViewModel> Workers { get; } = new();

    public ICommand ConnectCommand { get; }

    public ICommand DisconnectCommand { get; }

    public ICommand ExecuteCommand { get; }

    public ICommand CancelCommand { get; }

    public ICommand RefreshWorkersCommand { get; }

    public string Host
    {
        get => _host;
        set => SetField(ref _host, value ?? string.Empty);
    }

    public string PortText
    {
        get => _portText;
        set => SetField(ref _portText, value ?? string.Empty);
    }

    public string CommandText
    {
        get => _commandText;
        set => SetField(ref _commandText, value ?? string.Empty);
    }

    public string TimeoutText
    {
        get => _timeoutText;
        set => SetField(ref _timeoutText, value ?? string.Empty);
    }

    public bool IsConnected
    {
        get => _isConnected;
        private set
        {
            if (SetField(ref _isConnected, value))
                CommandManager.InvalidateRequerySuggested();
        }
    }
    public string WorkersStatus
    {
        get => _workersStatus;
        private set => SetField(ref _workersStatus, value ?? string.Empty);
    }

    public string StatusMessage
    {
        get => _statusMessage;
        private set => SetField(ref _statusMessage, value ?? string.Empty);
    }

    public CommandItemViewModel? SelectedCommand
    {
        get => _selectedCommand;
        set
        {
            if (SetField(ref _selectedCommand, value))
            {
                OnPropertyChanged(nameof(Output));
                CommandManager.InvalidateRequerySuggested();
            }
        }
    }

    public string Output => SelectedCommand?.Output ?? string.Empty;

    public async Task RefreshWorkersAsync(bool silent = false)
    {
        var client = _client;

        if (client is null || !IsConnected)
        {
            if (!silent)
            {
                WorkersStatus = "Нет соединения с диспетчером.";
            }

            return;
        }

        if (_isRefreshingWorkers)
            return;

        _isRefreshingWorkers = true;

        try
        {
            await client.RequestWorkersAsync();

            if (!silent)
            {
                WorkersStatus = "Запрос списка исполнителей отправлен.";
            }
        }
        catch (Exception ex)
        {
            if (!silent)
            {
                WorkersStatus = $"Ошибка запроса исполнителей: {ex.Message}";
            }
        }
        finally
        {
            _isRefreshingWorkers = false;
        }
    }
    public async Task ConnectAsync()
    {
        if (IsConnected)
            return;

        if (!int.TryParse(PortText, out var port))
        {
            StatusMessage = "Некорректный порт.";
            return;
        }

        try
        {
            StatusMessage = "Подключение...";

            var client = new DispatcherClient(
                new DispatcherClientOptions
                {
                    Host = Host,
                    Port = port
                });

            await client.ConnectAsync();

            Subscribe(client);

            _client = client;
            IsConnected = true;
            StatusMessage = "Подключено к диспетчеру.";
            
            StartWorkerRefreshTimer();
            _ = RefreshWorkersAsync(true);
        }
        catch (Exception ex)
        {
            IsConnected = false;
            StatusMessage = $"Ошибка подключения: {ex.Message}";
        }
    }

    public async Task DisconnectAsync()
    {
        StopWorkerRefreshTimer();
        
        var client = _client;
        _client = null;

        if (client is null)
            return;

        Unsubscribe(client);

        await client.DisconnectAsync();
        await client.DisposeAsync();

        IsConnected = false;
        StatusMessage = "Отключено.";
    }

    public async Task RunCommandAsync()
    {
        var client = _client;

        if (client is null || !IsConnected)
        {
            StatusMessage = "Нет соединения с диспетчером.";
            return;
        }

        if (string.IsNullOrWhiteSpace(CommandText))
        {
            StatusMessage = "Введите команду.";
            return;
        }

        int? timeoutMs = null;

        if (int.TryParse(TimeoutText, out var timeoutSeconds) && timeoutSeconds > 0)
        {
            timeoutMs = timeoutSeconds * 1000;
        }

        try
        {
            await client.ExecuteCommandAsync(CommandText, timeoutMs);

            Commands.Insert(
                0,
                new CommandItemViewModel
                {
                    CommandText = CommandText,
                    Status = "Отправлена"
                });

            StatusMessage = "Команда отправлена.";
        }
        catch (Exception ex)
        {
            StatusMessage = $"Ошибка отправки команды: {ex.Message}";
        }
    }

    public async Task CancelSelectedAsync()
    {
        var client = _client;
        var selected = SelectedCommand;

        if (client is null || selected is null)
            return;

        if (selected.CommandId == Guid.Empty)
        {
            StatusMessage = "Команда ещё не получила идентификатор.";
            return;
        }

        try
        {
            await client.CancelCommandAsync(selected.CommandId);
            StatusMessage = "Запрос отмены отправлен.";
        }
        catch (Exception ex)
        {
            StatusMessage = $"Ошибка отмены команды: {ex.Message}";
        }
    }

    public async ValueTask DisposeAsync()
    {
        StopWorkerRefreshTimer();

        var client = _client;
        _client = null;

        if (client is not null)
        {
            Unsubscribe(client);
            await client.DisposeAsync();
        }
    }

    private void Subscribe(DispatcherClient client)
    {
        client.CommandAccepted += OnCommandAccepted;
        client.CommandResultReceived += OnCommandResultReceived;
        client.CancelResponseReceived += OnCancelResponseReceived;
        client.ErrorReceived += OnErrorReceived;
        client.Disconnected += OnDisconnected;
        client.WorkersListReceived += OnWorkersListReceived;
    }

    private void Unsubscribe(DispatcherClient client)
    {
        client.CommandAccepted -= OnCommandAccepted;
        client.CommandResultReceived -= OnCommandResultReceived;
        client.CancelResponseReceived -= OnCancelResponseReceived;
        client.ErrorReceived -= OnErrorReceived;
        client.Disconnected -= OnDisconnected;
        client.WorkersListReceived -= OnWorkersListReceived;
    }

    private void OnCommandAccepted(object? sender, CommandAcceptedEventArgs e)
    {
        Post(() =>
        {
            var item = Commands.FirstOrDefault(x => x.CommandId == Guid.Empty);

            if (item is null)
            {
                item = new CommandItemViewModel();
                Commands.Insert(0, item);
            }

            item.CommandId = e.CommandId;
            item.WorkerId = e.WorkerId;
            item.Status = "Принята";

            SelectedCommand ??= item;
        });
    }

    private void OnCommandResultReceived(object? sender, CommandResultEventArgs e)
    {
        Post(() =>
        {
            var item = Commands.FirstOrDefault(x => x.CommandId == e.CommandId);

            if (item is null)
            {
                item = new CommandItemViewModel
                {
                    CommandId = e.CommandId
                };

                Commands.Insert(0, item);
            }

            item.UpdateFromResult(e);

            if (SelectedCommand?.CommandId == e.CommandId)
            {
                OnPropertyChanged(nameof(Output));
            }

            StatusMessage = $"Команда {e.CommandId.ToString()[..8]}: {e.Status}";
        });
    }

    private void OnCancelResponseReceived(object? sender, CancelCommandResponseEventArgs e)
    {
        Post(() =>
        {
            StatusMessage = e.Message ?? "Получен ответ на запрос отмены.";
        });
    }

    private void OnErrorReceived(object? sender, DispatcherErrorEventArgs e)
    {
        Post(() =>
        {
            StatusMessage = e.Message;
        });
    }

    private void OnDisconnected(object? sender, EventArgs e)
    {
        Post(() =>
        {
            StopWorkerRefreshTimer();

            IsConnected = false;
            StatusMessage = "Соединение с диспетчером потеряно.";
        });
    }

    private void Post(Action action)
    {
        if (_sync is null)
        {
            action();
        }
        else
        {
            _sync.Post(_ => action(), null);
        }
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

    private void OnWorkersListReceived(object? sender, WorkersListEventArgs e)
    {
        Post(() =>
        {
            Workers.Clear();

            foreach (var worker in e.Workers)
            {
                Workers.Add(new WorkerItemViewModel
                {
                    WorkerId = worker.WorkerId,
                    Name = worker.Name,
                    Status = worker.Status,
                    IsConnected = worker.IsConnected,
                    CpuPercent = worker.CpuPercent,
                    RamUsedMb = worker.RamUsedMb,
                    RamTotalMb = worker.RamTotalMb,
                    ActiveCommands = worker.ActiveCommands,
                    MaxParallelCommands = worker.MaxParallelCommands,
                    LoadScore = worker.LoadScore,
                    LastHeartbeatAtUtc = worker.LastHeartbeatAtUtc
                });
            }

            WorkersStatus = $"Исполнителей найдено: {e.Workers.Count} | Обновлено: {DateTime.Now:HH:mm:ss}";
        });
    }
    private void StartWorkerRefreshTimer()
    {
        if (_workerRefreshTimer is not null)
            return;

        _workerRefreshTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(5)
        };

        _workerRefreshTimer.Tick += OnWorkerRefreshTimerTick;
        _workerRefreshTimer.Start();
    }

    private void StopWorkerRefreshTimer()
    {
        if (_workerRefreshTimer is null)
            return;

        _workerRefreshTimer.Tick -= OnWorkerRefreshTimerTick;
        _workerRefreshTimer.Stop();
        _workerRefreshTimer = null;
    }

    private void OnWorkerRefreshTimerTick(object? sender, EventArgs e)
    {
        if (!IsConnected)
            return;

        _ = RefreshWorkersAsync(true);
    }
}