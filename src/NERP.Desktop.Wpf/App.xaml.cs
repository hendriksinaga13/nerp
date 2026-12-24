using System.Windows;
using System.Windows.Threading;
using NERP.Desktop.Core.Mvvm;
using NERP.Desktop.Wpf.Services;

namespace NERP.Desktop.Wpf;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += OnDomainUnhandledException;
        TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;
        AsyncRelayCommand.UnhandledCommandException += OnCommandException;
        base.OnStartup(e);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        DispatcherUnhandledException -= OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException -= OnDomainUnhandledException;
        TaskScheduler.UnobservedTaskException -= OnUnobservedTaskException;
        AsyncRelayCommand.UnhandledCommandException -= OnCommandException;
        LocalServerBootstrapper.ShutdownLocalServer();
        base.OnExit(e);
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        e.Handled = true;
        ShowSafeError(e.Exception);
    }

    private static void OnDomainUnhandledException(object sender, UnhandledExceptionEventArgs e)
    {
        if (e.ExceptionObject is Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[NERP FATAL] {ex}");
        }
    }

    private static void OnUnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs e)
    {
        e.SetObserved();
        System.Diagnostics.Debug.WriteLine($"[NERP UNOBSERVED TASK] {e.Exception}");
    }

    private void OnCommandException(object? sender, Exception ex)
    {
        Dispatcher.BeginInvoke(new Action(() => ShowSafeError(ex)));
    }

    private void ShowSafeError(Exception ex)
    {
        if (MainWindow is MainWindow mw)
        {
            mw.ReportUnhandledException(ex);
            return;
        }

        MessageBox.Show(
            $"Terjadi kendala tak terduga:\n{ex.Message}",
            "NERP Enterprise V3",
            MessageBoxButton.OK,
            MessageBoxImage.Warning);
    }
}
