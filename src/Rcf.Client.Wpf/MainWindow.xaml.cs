using System;
using System.Windows;
using Rcf.Client.Wpf.ViewModels;

namespace Rcf.Client.Wpf;

/// <summary>
/// Логика взаимодействия для MainWindow.xaml
/// </summary>
public partial class MainWindow : Window
{
    private readonly MainViewModel _viewModel;

    public MainWindow()
    {
        InitializeComponent();

        _viewModel = new MainViewModel();
        DataContext = _viewModel;
    }

    protected override async void OnClosed(EventArgs e)
    {
        base.OnClosed(e);

        await _viewModel.DisposeAsync();
    }
}