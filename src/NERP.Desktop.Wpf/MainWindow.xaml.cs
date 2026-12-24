using System.ComponentModel;
using System.Net.Http;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using NERP.Desktop.Core.Services;
using NERP.Desktop.Core.ViewModels;
using NERP.Desktop.Wpf.Services;

namespace NERP.Desktop.Wpf;

public partial class MainWindow : Window, INotifyPropertyChanged
{
    private readonly NerpDesktopApiClient _apiClient;
    private readonly ShellViewModel _shell;

    public MainWindow()
    {
        InitializeComponent();

        var tokenStore = new DpapiTokenStore();
        var configStore = new FileClientConfigStore();
        _apiClient = new NerpDesktopApiClient(new HttpClient(), tokenStore);
        _shell = new ShellViewModel(_apiClient, tokenStore, configStore);
        _shell.PropertyChanged += OnShellPropertyChanged;
        _shell.Login.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(LoginViewModel.IsReLoginModal))
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ShowLoginOverlay)));
        };

        DataContext = _shell;
        Loaded += OnWindowLoaded;
        Closed += (_, _) => LocalServerBootstrapper.ShutdownLocalServer();
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public bool ShowLoginOverlay => !_shell.IsAuthenticated || _shell.Login.IsReLoginModal;

    public void ReportUnhandledException(Exception ex)
    {
        _shell.ShowUnexpectedError(ex);
    }

    private async void OnWindowLoaded(object sender, RoutedEventArgs e)
    {
        try
        {
            _apiClient.BaseUrl = _shell.Login.ServerUrl;
            await LocalServerBootstrapper.EnsureLocalServerRunningAsync(_shell.Login.ServerUrl);
            var restored = await _shell.TryRestoreSessionAsync();
            if (!restored)
            {
                await _shell.FirstRunSetup.CheckIfSetupRequiredAsync();
            }
        }
        catch (Exception ex)
        {
            _shell.ShowUnexpectedError(ex);
        }
    }

    private void OnShellPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ShellViewModel.IsAuthenticated))
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ShowLoginOverlay)));
        }
        else if (e.PropertyName == nameof(ShellViewModel.IsDarkTheme))
        {
            ApplyTheme(_shell.IsDarkTheme);
        }
    }

    private static void ApplyTheme(bool isDark)
    {
        var uri = new Uri(isDark ? "Themes/DarkTheme.xaml" : "Themes/LightTheme.xaml", UriKind.Relative);
        var dicts = Application.Current.Resources.MergedDictionaries;
        dicts.Clear();
        dicts.Add(new ResourceDictionary { Source = uri });
    }

    private void OnPasswordChanged(object sender, RoutedEventArgs e)
    {
        if (sender is PasswordBox pb)
            _shell.Login.Password = pb.Password;
    }

    private void OnSetupPasswordChanged(object sender, RoutedEventArgs e)
    {
        if (sender is PasswordBox pb)
            _shell.FirstRunSetup.AdminPassword = pb.Password;
    }

    private void OnSetupConfirmPasswordChanged(object sender, RoutedEventArgs e)
    {
        if (sender is PasswordBox pb)
            _shell.FirstRunSetup.ConfirmPassword = pb.Password;
    }

    private void OnLoginPasswordKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && _shell.Login.LoginCommand.CanExecute(null))
        {
            _shell.Login.LoginCommand.Execute(null);
            e.Handled = true;
        }
    }

    private void OnSetupConfirmPasswordKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && _shell.FirstRunSetup.CompleteSetupCommand.CanExecute(null))
        {
            _shell.FirstRunSetup.CompleteSetupCommand.Execute(null);
            e.Handled = true;
        }
    }

    private void OnWindowPreviewTextInput(object sender, TextCompositionEventArgs e)
    {
        if (!string.IsNullOrEmpty(e.Text))
            _shell.BarcodeBuffer.ProcessKey(e.Text[0], isEnter: false, DateTimeOffset.UtcNow);
    }

    private void OnWindowPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            if (_shell.BarcodeBuffer.ProcessKey('\r', isEnter: true, DateTimeOffset.UtcNow))
            {
                e.Handled = true;
                return;
            }

            if (Keyboard.FocusedElement is TextBox { AcceptsReturn: false } tb)
            {
                tb.MoveFocus(new TraversalRequest(FocusNavigationDirection.Next));
                e.Handled = true;
            }
        }
    }

    private void OnCancelSensitiveActionClick(object sender, RoutedEventArgs e) =>
        _shell.SensitiveActionModal.Cancel();

    private async void OnConfirmSensitiveActionClick(object sender, RoutedEventArgs e)
    {
        try
        {
            await _shell.SensitiveActionModal.ConfirmAsync();
        }
        catch (Exception ex)
        {
            _shell.ShowUnexpectedError(ex);
        }
    }
}
