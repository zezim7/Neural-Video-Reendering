using System.IO;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using VideoNR;
using VideoNR.Services;

internal static class UpdateChecks
{
    private const string Amd = "VideoNR-AMD-Setup-win-x64.exe";
    private const string Nvidia = "VideoNR-NVIDIA-Setup-win-x64.exe";
    private const string Tag = "v99.10.2";
    private static readonly byte[] Payload = "test installer bytes"u8.ToArray();
    private static readonly string Hash = Convert.ToHexString(SHA256.HashData(Payload));
    private static readonly string Manifest = $"{Hash}  {Amd}\r\n{Hash}  {Nvidia}\r\n";

    private static string Release(string tag, bool preview = false, bool draft = false)
    {
        object Asset(string name, long size, string? sha = null) => new
        {
            name, size, state = "uploaded", digest = sha,
            browser_download_url = $"{UpdateService.Releases}/download/{tag}/{name}"
        };
        return JsonSerializer.Serialize(new
        {
            tag_name = tag, prerelease = preview, draft,
            assets = new[] { Asset(Nvidia, Payload.Length, "sha256:" + Hash), Asset(Amd, Payload.Length),
                              Asset("SHA256SUMS.txt", Encoding.UTF8.GetByteCount(Manifest)) }
        });
    }

    private sealed class Stub(Func<Uri, HttpResponseMessage> reply) : HttpMessageHandler
    {
        internal int Calls;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Calls++;
            return Task.FromResult(reply(request.RequestUri!));
        }
    }

    private static HttpResponseMessage Ok(string value) => new(HttpStatusCode.OK) { Content = new StringContent(value) };
    private static void Check(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
    }

    internal static void Run(string root, Action<Window, string, FrameworkElement?> snapshot)
    {
        var folder = Path.Combine(root, "update-tests");
        Task.Run(() => RunServiceTests(folder)).GetAwaiter().GetResult();

        var tag = "v" + UpdateService.CurrentVersion;
        var stub = new Stub(_ => Ok(Release(tag)));
        using var client = new HttpClient(stub);
        var editor = new Editor(Path.Combine(root, "updates.json"))
        {
            WindowState = WindowState.Normal, UpdateSource = new UpdateService(client, "AMD")
        };
        editor.Show();
        editor.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
        Check(stub.Calls == 0 && editor.CheckUpdatesButton.IsVisible, "A consulta deve ser manual.");
        snapshot(editor, "update-button.png", editor.CheckUpdatesButton);
        editor.CheckUpdatesButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        editor.CheckUpdatesButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        editor.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
        var window = editor.OwnedWindows.OfType<UpdateWindow>().Single();
        Check(stub.Calls == 1 && window.Heading.Text == "Video NR está atualizado" && !window.Primary.IsVisible,
            "A consulta não pode duplicar janelas ou instalar a versão atual.");
        snapshot(window, "update-check.png", null);
        window.Close();
        tag = Tag;
        editor.CheckUpdatesButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        editor.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
        var available = editor.OwnedWindows.OfType<UpdateWindow>().Single();
        Check(stub.Calls == 2 && available.Primary.IsVisible && available.Detail.Text.Contains(Amd)
            && available.Primary.Content?.ToString() == "Baixar instalador", "Aguardar confirmação antes de baixar.");
        snapshot(available, "update-available-test.png", null);
        available.Close();
        editor.Close();
        Console.WriteLine("Atualização manual, pacotes AMD e NVIDIA, integridade e janela de atualização verificados.");
    }

    private static async Task RunServiceTests(string root)
    {
        Directory.CreateDirectory(Path.Combine(root, "motor"));
        var motor = Path.Combine(root, "motor");
        File.WriteAllText(Path.Combine(motor, "veyra_qml_ui.exe"), "");
        File.WriteAllText(Path.Combine(motor, "package-manifest.json"),
            JsonSerializer.Serialize(new { version = EngineLocator.ExpectedVersion, gpuPackage = "AMD" }));
        Check(UpdateService.InstalledVendor(root) == null, "Não instalar na cópia portátil.");
        File.WriteAllText(Path.Combine(root, "unins000.exe"), "");
        Check(UpdateService.InstalledVendor(root) == "AMD", "Escolher o fornecedor do pacote instalado.");

        var bytes = Payload;
        int installerRequests = 0;
        var redirect = "release-assets.githubusercontent.com";
        using var http = new HttpClient(new Stub(uri =>
        {
            if (uri.AbsolutePath.EndsWith("/latest")) return Ok(Release("windows-1234"));
            if (uri.AbsolutePath.EndsWith("/releases")) return Ok($"[{Release("v101.0.0", true)},{Release(Tag)}]");
            if (uri.AbsolutePath.EndsWith("/SHA256SUMS.txt")) return Ok(Manifest);
            if (uri.Host == "github.com" && uri.AbsolutePath.EndsWith("/" + Amd))
            {
                installerRequests++;
                return new HttpResponseMessage(HttpStatusCode.Redirect) { Headers = { Location = new Uri($"https://{redirect}/asset") } };
            }
            Check(uri.Host == "release-assets.githubusercontent.com", "Redirecionamento inesperado.");
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(bytes) };
        }));

        var amd = new UpdateService(http, "AMD");
        EditorRelease? Parse(string json, string? vendor)
        {
            using var doc = JsonDocument.Parse(json);
            return new UpdateService(http, vendor).Parse(doc.RootElement);
        }

        var release = await amd.CheckAsync(default);
        Check(release.Installer?.Name == Amd && release.IsNewerThan(new Version(99, 9, 10))
            && !release.IsNewerThan(new Version(99, 10, 2, 0)) && !release.IsNewerThan(new Version(100, 0, 0)),
            "A comparação de versões deve ser numérica.");
        Check(Parse(Release(Tag), "NVIDIA")?.Installer?.Name == Nvidia, "Não misturar instaladores.");
        Check(Parse(Release(Tag), null)?.Installer == null, "Fornecedor desconhecido deve usar a página da versão.");
        Check(Parse(Release(Tag, draft: true), "AMD") == null && Parse(Release("v1.0.0-beta"), "AMD") == null,
            "Ignorar rascunhos e testes.");
        Check(Parse(Release(Tag).Replace("github.com", "example.invalid"), "AMD")?.Installer == null,
            "Não aceitar ativos de outros sites.");
        var stage = Path.Combine(root, "Updates");
        var wrongDigest = release with { Installer = release.Installer! with { Digest = "sha256:" + new string('0', 64) } };
        try
        {
            using var invalid = await amd.DownloadAsync(wrongDigest, root, null, default);
            throw new InvalidOperationException("Digest divergente aceito.");
        }
        catch (InvalidDataException) { }
        Check(installerRequests == 0, "Não iniciar o download sem confirmar o SHA-256.");
        using (var file = await amd.DownloadAsync(release, root, null, default))
        {
            var path = Directory.GetFiles(stage).Single();
            try { File.Delete(path); throw new InvalidOperationException("O instalador não está bloqueado."); }
            catch (IOException) { }
        }
        Check(!Directory.EnumerateFiles(stage).Any(), "Remover o download descartado.");
        bytes = new byte[Payload.Length];
        await RejectDownload();
        bytes = new byte[Payload.Length - 1];
        await RejectDownload();
        redirect = "example.invalid";
        await RejectDownload();

        using var cancelled = new CancellationTokenSource();
        cancelled.Cancel();
        try { await amd.CheckAsync(cancelled.Token); throw new InvalidOperationException("Cancelamento ignorado."); }
        catch (OperationCanceledException) { }

        async Task RejectDownload()
        {
            try
            {
                using var invalid = await amd.DownloadAsync(release, root, null, default);
                throw new InvalidOperationException("Download inválido aceito.");
            }
            catch (InvalidDataException) { }
            Check(!Directory.EnumerateFiles(stage).Any(), "Não manter arquivos inválidos.");
        }
    }
}
