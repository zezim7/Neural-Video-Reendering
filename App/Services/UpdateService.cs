using System.IO;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace VideoNR.Services;

internal sealed record ReleaseAsset(string Name, long Size, string? Digest);
internal sealed record EditorRelease(Version Version, string Tag, ReleaseAsset? Installer, ReleaseAsset? Checksums)
{
    internal string Page => $"{UpdateService.Releases}/tag/{Tag}";
    internal string Download(ReleaseAsset asset) => $"{UpdateService.Releases}/download/{Tag}/{asset.Name}";
    internal bool IsNewerThan(Version current) => Version > new Version(current.Major, current.Minor, Math.Max(0, current.Build));
}

internal sealed class UpdateService
{
    private const string Repo = "zezim7/Neural-Video-Reendering";
    internal const string Releases = $"https://github.com/{Repo}/releases";
    private const string Api = $"https://api.github.com/repos/{Repo}/releases";
    private const long InstallerLimit = 2L * 1024 * 1024 * 1024;
    private const int SumsLimit = 64 * 1024;
    private static readonly HttpClient Client = new(new HttpClientHandler
    {
        AllowAutoRedirect = false,
        UseCookies = false
    }) { Timeout = TimeSpan.FromSeconds(30) };

    private readonly HttpClient http;
    private readonly string? vendor;

    internal static Version CurrentVersion { get; } = GetVersion();

    private static Version GetVersion()
    {
        var v = typeof(UpdateService).Assembly.GetName().Version!;
        return new Version(v.Major, v.Minor, v.Build);
    }

    internal UpdateService() : this(Client, InstalledVendor(AppContext.BaseDirectory)) { }

    internal UpdateService(HttpClient http, string? vendor)
    {
        this.http = http;
        this.vendor = vendor is "NVIDIA" or "AMD" ? vendor : null;
    }

    // The NR model can change while editing. Only the bundled package identifies an installation.
    internal static string? InstalledVendor(string directory)
    {
        if (!File.Exists(Path.Combine(directory, "unins000.exe"))) return null;
        bool nvidia = EngineLocator.FindBundledEngine("NVIDIA", directory) != null;
        bool amd = EngineLocator.FindBundledEngine("AMD", directory) != null;
        if (nvidia == amd) return null;
        return nvidia ? "NVIDIA" : "AMD";
    }

    internal async Task<EditorRelease> CheckAsync(CancellationToken ct)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(15));
        var data = await ReadSmallAsync(Api + "/latest", 512 * 1024, timeout.Token).ConfigureAwait(false);
        using var document = JsonDocument.Parse(data);
        if (Parse(document.RootElement) is { } latest) return latest;

        // Manual builds can use windows-<commit> tags. They are not versioned releases.
        var list = await ReadSmallAsync(Api + "?per_page=20", 2 * 1024 * 1024, timeout.Token).ConfigureAwait(false);
        using var releases = JsonDocument.Parse(list);
        if (releases.RootElement.ValueKind == JsonValueKind.Array)
        {
            foreach (var entry in releases.RootElement.EnumerateArray())
                if (Parse(entry) is { } stable) return stable;
        }
        throw new InvalidDataException("Não encontrei uma versão estável numerada no GitHub.");
    }

    internal EditorRelease? Parse(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object || !IsFalse(root, "draft") || !IsFalse(root, "prerelease"))
            return null;
        var tag = Field(root, "tag_name");
        if (string.IsNullOrEmpty(tag)) return null;
        var number = tag[0] is 'v' or 'V' ? tag[1..] : tag;
        if (!Version.TryParse(number, out var version) || version.Build < 0 || version.Revision >= 0
            || version.ToString() != number) return null;

        var release = new EditorRelease(version, tag, null, null);
        if (vendor == null || !root.TryGetProperty("assets", out var assets) || assets.ValueKind != JsonValueKind.Array)
            return release;
        var installer = Find($"VideoNR-{vendor}-Setup-win-x64.exe", InstallerLimit);
        var sums = Find("SHA256SUMS.txt", SumsLimit);
        return release with { Installer = installer, Checksums = sums };

        ReleaseAsset? Find(string name, long limit)
        {
            ReleaseAsset? found = null;
            foreach (var asset in assets.EnumerateArray())
            {
                if (asset.ValueKind != JsonValueKind.Object || Field(asset, "name") != name) continue;
                if (found != null || Field(asset, "state") != "uploaded"
                    || !asset.TryGetProperty("size", out var size) || size.ValueKind != JsonValueKind.Number
                    || !size.TryGetInt64(out var bytes) || bytes <= 0 || bytes > limit) return null;
                found = new ReleaseAsset(name, bytes, Field(asset, "digest"));
                if (Field(asset, "browser_download_url") != release.Download(found)) return null;
            }
            return found;
        }
    }

    private static string? Field(JsonElement item, string name) =>
        item.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static bool IsFalse(JsonElement item, string name) =>
        item.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.False;

    private async Task<HttpResponseMessage> OpenAsync(string url, CancellationToken token)
    {
        var uri = new Uri(url);
        bool api = uri.Host == "api.github.com";
        for (int hop = 0; ; hop++)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, uri);
            request.Headers.UserAgent.ParseAdd($"VideoNR/{CurrentVersion}");
            if (api) request.Headers.Accept.ParseAdd("application/vnd.github+json");
            var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token).ConfigureAwait(false);
            if (response.StatusCode == HttpStatusCode.OK) return response;
            using (response)
            {
                if (response.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.TooManyRequests)
                    throw new HttpRequestException("O GitHub limitou as consultas. Tente novamente mais tarde.", null, response.StatusCode);
                if (api || hop >= 3 || response.StatusCode is not (HttpStatusCode.Redirect or HttpStatusCode.TemporaryRedirect
                    or HttpStatusCode.MovedPermanently or HttpStatusCode.PermanentRedirect or HttpStatusCode.SeeOther))
                    throw new HttpRequestException("Resposta inesperada do GitHub.", null, response.StatusCode);
                var next = response.Headers.Location;
                if (next is not { IsAbsoluteUri: true, Scheme: "https", IsDefaultPort: true, UserInfo.Length: 0 }
                    || next.Host is not ("release-assets.githubusercontent.com" or "objects.githubusercontent.com"))
                    throw new InvalidDataException("O endereço de download não pertence ao GitHub.");
                uri = next;
            }
        }
    }

    private async Task<byte[]> ReadSmallAsync(string url, int limit, CancellationToken ct)
    {
        using var response = await OpenAsync(url, ct).ConfigureAwait(false);
        if (response.Content.Headers.ContentLength > limit) throw new InvalidDataException("Resposta do GitHub muito grande.");
        await using var input = await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
        using var buffer = new MemoryStream();
        await CopyLimitedAsync(input, buffer, limit, null, ct).ConfigureAwait(false);
        return buffer.ToArray();
    }

    internal static byte[] ExpectedHash(string manifest, ReleaseAsset installer)
    {
        string? hash = null;
        using var lines = new StringReader(manifest.TrimStart('\uFEFF'));
        while (lines.ReadLine() is { } line)
        {
            if (line.Length < 66 || !char.IsWhiteSpace(line[64])) continue;
            var file = line[64..].TrimStart();
            if (file.StartsWith('*')) file = file[1..];
            if (file != installer.Name) continue;
            if (hash != null || !line[..64].All(Uri.IsHexDigit))
                throw new InvalidDataException("SHA-256 inválido ou duplicado.");
            hash = line[..64];
        }
        if (hash == null || (installer.Digest != null
            && !string.Equals(installer.Digest, "sha256:" + hash, StringComparison.OrdinalIgnoreCase)))
            throw new InvalidDataException("Não foi possível confirmar o SHA-256 do instalador.");
        return Convert.FromHexString(hash);
    }

    private static async Task<long> CopyLimitedAsync(Stream input, Stream output, long limit, IProgress<int>? progress, CancellationToken ct)
    {
        var buffer = new byte[81920];
        long total = 0;
        int last = -1;
        int read;
        while ((read = await input.ReadAsync(buffer, ct).ConfigureAwait(false)) > 0)
        {
            total += read;
            if (total > limit) throw new InvalidDataException("O download excedeu o tamanho esperado.");
            await output.WriteAsync(buffer.AsMemory(0, read), ct).ConfigureAwait(false);
            int percent = (int)(100 * total / limit);
            if (percent == last) continue;
            last = percent;
            progress?.Report(percent);
        }
        return total;
    }

    internal async Task<VerifiedInstaller> DownloadAsync(EditorRelease release, string root, IProgress<int>? progress, CancellationToken ct)
    {
        var setup = release.Installer;
        var sums = release.Checksums;
        if (setup == null || sums == null || vendor == null || setup.Name != $"VideoNR-{vendor}-Setup-win-x64.exe"
            || !release.IsNewerThan(CurrentVersion))
            throw new InvalidDataException("Não há instalador compatível para esta versão.");

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromMinutes(45));
        var token = timeout.Token;
        var manifest = await ReadSmallAsync(release.Download(sums), SumsLimit, token).ConfigureAwait(false);
        if (manifest.Length != sums.Size || (sums.Digest != null && !string.Equals(sums.Digest,
            "sha256:" + Convert.ToHexString(SHA256.HashData(manifest)), StringComparison.OrdinalIgnoreCase)))
            throw new InvalidDataException("O arquivo de verificação não confere com a publicação no GitHub.");
        var expected = ExpectedHash(Encoding.UTF8.GetString(manifest), setup);

        using var response = await OpenAsync(release.Download(setup), token).ConfigureAwait(false);
        if (response.Content.Headers.ContentLength is long length && length != setup.Size)
            throw new InvalidDataException("O tamanho do instalador não confere.");
        await using var input = await response.Content.ReadAsStreamAsync(token).ConfigureAwait(false);
        var path = VerifiedInstaller.NewPath(root);
        var output = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, true);
        try
        {
            await using (var file = output)
            {
                if (await CopyLimitedAsync(input, file, setup.Size, progress, token).ConfigureAwait(false) != setup.Size)
                    throw new InvalidDataException("Download incompleto. Tente novamente.");
            }
            return await VerifiedInstaller.OpenAsync(path, expected, token).ConfigureAwait(false);
        }
        catch
        {
            VerifiedInstaller.Delete(path);
            throw;
        }
    }
}
