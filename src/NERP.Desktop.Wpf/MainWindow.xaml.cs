using System.Net.Http;
using System.Windows;
using System.Windows.Controls;
using NERP.Desktop.Wpf.Services;
using NERP.Desktop.Wpf.ViewModels;

namespace NERP.Desktop.Wpf;

public partial class MainWindow : Window
{
    private readonly MainViewModel _viewModel;

    public MainWindow()
    {
        InitializeComponent();
        var tokenStore = new DpapiTokenStore();
        _viewModel = new MainViewModel(new NerpApiClient(new HttpClient(), tokenStore));
        DataContext = _viewModel;
    }

    private async void OnCheckHealthClick(object sender, RoutedEventArgs e) =>
        await _viewModel.CheckHealthAsync(CancellationToken.None);

    private async void OnLoginClick(object sender, RoutedEventArgs e)
    {
        await _viewModel.LoginAsync(PasswordInput.Password, CancellationToken.None);
        PasswordInput.Clear();
    }

    private async void OnLegalEntityChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_viewModel.SelectedLegalEntity is not null)
        {
            await _viewModel.LoadBranchesAsync(CancellationToken.None);
        }
    }

    private void OnLogoutClick(object sender, RoutedEventArgs e) => _viewModel.Logout();
}
