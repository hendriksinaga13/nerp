using System.Net.Http;
using System.Windows;
using NERP.Desktop.Wpf.Services;
using NERP.Desktop.Wpf.ViewModels;

namespace NERP.Desktop.Wpf;

public partial class MainWindow : Window
{
    private readonly MainViewModel _viewModel;

    public MainWindow()
    {
        InitializeComponent();
        _viewModel = new MainViewModel(new NerpApiClient(new HttpClient()));
        DataContext = _viewModel;
    }

    private async void OnCheckHealthClick(object sender, RoutedEventArgs e)
    {
        await _viewModel.CheckHealthAsync(CancellationToken.None);
    }
}
