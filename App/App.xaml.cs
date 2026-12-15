using System.Windows;
using System.Windows.Threading;

namespace VideoNR;

public partial class App : Application
{
    // Signal the installer while any editor window is in use.
    private readonly Mutex running = new(false, "VideoNR.Editor.Running");

    protected override void OnExit(ExitEventArgs e)
    {
        running.Dispose();
        base.OnExit(e);
    }

    protected override void OnStartup(StartupEventArgs e)
    {
        DispatcherUnhandledException += OnUnhandledException;
        base.OnStartup(e);
    }

    private static void OnUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        MessageBox.Show(
            $"Ocorreu um erro inesperado:\n\n{e.Exception.Message}",
            "Vídeo NR — Erro",
            MessageBoxButton.OK,
            MessageBoxImage.Error);
        e.Handled = true;
    }
}
