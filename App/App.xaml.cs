using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Threading;
using VideoNR.Services;

namespace VideoNR;

public partial class App : Application
{
    // Signal the installer while any editor window is in use.
    private readonly Mutex running = new(false, "VideoNR.Editor.Running");

    internal VerifiedInstaller? PendingInstaller { get; set; }

    protected override void OnExit(ExitEventArgs e)
    {
        // Inno Setup checks the editor mutex before it lets the user proceed.
        running.Dispose();
        if (PendingInstaller is { } installer)
        {
            using (installer)
            {
                try { installer.Launch(); }
                catch (Exception ex) when (ex is Win32Exception or IOException or InvalidOperationException or UnauthorizedAccessException)
                {
                    MessageBox.Show("Não foi possível iniciar o instalador. Abra o Video NR e tente novamente.",
                        "Atualização do Video NR", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            }
        }
        base.OnExit(e);
    }

    protected override void OnStartup(StartupEventArgs e)
    {
        DispatcherUnhandledException += OnUnhandledException;
        _ = Task.Run(VerifiedInstaller.Cleanup);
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
