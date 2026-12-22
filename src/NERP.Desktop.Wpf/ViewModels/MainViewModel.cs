using System.ComponentModel;
using System.Runtime.CompilerServices;
using NERP.Desktop.Wpf.Services;

namespace NERP.Desktop.Wpf.ViewModels;

public sealed class MainViewModel(NerpApiClient apiClient) : INotifyPropertyChanged
{
    private string _apiBaseUrl = "http://localhost:5080";
    private string _statusMessage = "Idle. Click 'Check API Health' to verify connection to NERP.Api.";

    public event PropertyChangedEventHandler? PropertyChanged;

    public string ApiBaseUrl
    {
        get => _apiBaseUrl;
        set
        {
            if (_apiBaseUrl != value)
            {
                _apiBaseUrl = value;
                OnPropertyChanged();
            }
        }
    }

    public string StatusMessage
    {
        get => _statusMessage;
        private set
        {
            if (_statusMessage != value)
            {
                _statusMessage = value;
                OnPropertyChanged();
            }
        }
    }

    public async Task CheckHealthAsync(CancellationToken cancellationToken)
    {
        StatusMessage = "Checking NERP.Api health...";
        try
        {
            var payload = await apiClient.GetHealthAsync(ApiBaseUrl, cancellationToken);
            StatusMessage = $"Connected: {payload}";
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or UriFormatException)
        {
            StatusMessage = $"Connection failed: {ex.Message}";
        }
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
