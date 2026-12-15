using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Windows;
using VideoNR.Helpers;
using VideoNR.Services;

namespace VideoNR;

internal partial class UpdateWindow : Window
{
    private readonly Editor editor;
    private readonly UpdateService service;
    private readonly CancellationTokenSource lifetime = new();
    private EditorRelease? release;
    private VerifiedInstaller? installer;
    private bool working;

    internal UpdateWindow(Editor editor, UpdateService service)
    {
        InitializeComponent();
        Owner = this.editor = editor;
        this.service = service;
        WindowDarkMode.Apply(this);
        Installed.Text = $"Video NR   ·   Versão instalada {UpdateService.CurrentVersion}";
        ContentRendered += FirstCheck;
    }

    private async void FirstCheck(object? sender, EventArgs e)
    {
        ContentRendered -= FirstCheck;
        await RunAsync(download: false);
    }

    private void ShowResult(string title, string detail, string? action = null)
    {
        Heading.Text = title;
        Detail.Text = detail;
        Meter.Visibility = Visibility.Collapsed;
        Dismiss.Content = "Fechar";
        Primary.Content = action;
        Primary.Visibility = action == null ? Visibility.Collapsed : Visibility.Visible;
        ReleaseLink.Visibility = Visibility.Visible;
    }

    private async Task RunAsync(bool download)
    {
        if (working || lifetime.IsCancellationRequested) return;
        working = true;
        var token = lifetime.Token;
        Primary.Visibility = ReleaseLink.Visibility = Visibility.Collapsed;
        Dismiss.Content = "Cancelar";
        try
        {
            if (!download)
            {
                Heading.Text = "Verificando atualizações…";
                Detail.Text = "Consultando a última versão estável no GitHub.";
                release = await service.CheckAsync(token);
                if (token.IsCancellationRequested) return;
                if (!release.IsNewerThan(UpdateService.CurrentVersion))
                {
                    editor.UpdateLabel.Text = "Verificar atualizações";
                    ShowResult("Video NR está atualizado", $"A versão estável mais recente no GitHub é a {release.Version}.");
                    return;
                }
                editor.UpdateLabel.Text = $"Atualização {release.Version}";
                var title = $"Video NR {release.Version} disponível";
                if (release.Installer is not { } setup || release.Checksums == null)
                {
                    ShowResult(title, "Abra a página da versão e escolha o pacote da sua GPU. Se usa a versão portátil, escolha o ZIP.");
                    return;
                }
                var size = setup.Size < 1_000_000 ? "Menos de 1 MB" : $"{setup.Size / 1_000_000d:N0} MB";
                ShowResult(title, $"{setup.Name}\n{size}   ·   Você pode editar durante o download.",
                    "Baixar instalador");
                return;
            }

            Heading.Text = "Baixando atualização…";
            Detail.Text = "Consultando o SHA-256 do instalador.";
            Meter.Value = 0;
            Meter.Visibility = Visibility.Visible;
            var progress = new Progress<int>(value =>
            {
                if (!working || token.IsCancellationRequested) return;
                Meter.Value = value;
                Detail.Text = value == 100 ? "Verificando o SHA-256 do instalador…" : $"Download do instalador em {value}%.";
            });
            var verified = await service.DownloadAsync(release!, VerifiedInstaller.Root, progress, token);
            if (token.IsCancellationRequested) { verified.Dispose(); return; }
            installer = verified;
            ShowResult($"Versão {release!.Version} pronta", "SHA-256 confirmado. Salve as alterações se o editor solicitar. O instalador abrirá depois que o editor fechar.",
                "Fechar e instalar");
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException or IOException
            or InvalidDataException or UnauthorizedAccessException or JsonException or System.Security.Cryptography.CryptographicException)
        {
            if (token.IsCancellationRequested) return;
            var message = ex switch
            {
                InvalidDataException => ex.Message,
                HttpRequestException { StatusCode: HttpStatusCode.TooManyRequests or HttpStatusCode.Forbidden } => ex.Message,
                OperationCanceledException => "A operação demorou demais. Confira a conexão e tente novamente.",
                UnauthorizedAccessException => "Sem permissão para salvar o instalador.",
                IOException when download => "Download interrompido. Confira a conexão e o espaço disponível.",
                _ => "Não foi possível consultar o GitHub. Confira sua conexão e tente novamente."
            };
            if (!download) release = null;
            ShowResult(download ? "Falha no download" : "Falha na verificação", message, "Tentar novamente");
        }
        finally { working = false; }
    }

    private async void PrimaryClick(object sender, RoutedEventArgs e)
    {
        if (working) return;
        if (installer == null)
        {
            await RunAsync(download: release != null);
            return;
        }

        // Closing the editor closes its owned windows too. Transfer the file lock first.
        var ready = installer;
        installer = null;
        if (editor.TryInstall(ready)) return;
        installer = ready;
        Detail.Text = "Instalação adiada. Conclua o trabalho em andamento e tente novamente.";
    }

    private void ReleaseClick(object sender, RoutedEventArgs e)
    {
        try
        {
            using var process = Process.Start(new ProcessStartInfo(release?.Page ?? UpdateService.Releases) { UseShellExecute = true });
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException)
        {
            Detail.Text = $"Abra {release?.Page ?? UpdateService.Releases} no navegador.";
        }
    }

    private void DismissClick(object sender, RoutedEventArgs e) => Close();

    protected override void OnClosed(EventArgs e)
    {
        lifetime.Cancel();
        lifetime.Dispose();
        installer?.Dispose();
        base.OnClosed(e);
    }
}
