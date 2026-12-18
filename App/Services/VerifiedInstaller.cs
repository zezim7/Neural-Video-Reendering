using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;

namespace VideoNR.Services;

// Owns the download until the installer starts. A read lock prevents writes and replacement.
internal sealed class VerifiedInstaller : IDisposable
{
    private readonly FileStream file;
    private bool launched;

    private VerifiedInstaller(FileStream file) => this.file = file;

    internal static string Root => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "VideoNR");

    internal static string NewPath(string root)
    {
        var folder = EnsureDirectory(root);
        var stage = EnsureDirectory(Path.Combine(folder.FullName, "Updates"));
        return Path.Combine(stage.FullName, $"VideoNR-{Guid.NewGuid():N}.exe");

        static DirectoryInfo EnsureDirectory(string name)
        {
            var info = Directory.CreateDirectory(name);
            if (info.Attributes.HasFlag(FileAttributes.ReparsePoint))
                throw new IOException("Pasta de atualização inválida.");
            return info;
        }
    }

    internal static async Task<VerifiedInstaller> OpenAsync(string path, byte[] expected, CancellationToken token)
    {
        var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 81920,
            FileOptions.Asynchronous | FileOptions.SequentialScan);
        try
        {
            var digest = await SHA256.HashDataAsync(file, token).ConfigureAwait(false);
            token.ThrowIfCancellationRequested();
            if (!CryptographicOperations.FixedTimeEquals(digest, expected))
                throw new InvalidDataException("O SHA-256 do instalador não confere. O arquivo foi descartado.");
            return new VerifiedInstaller(file);
        }
        catch
        {
            file.Dispose();
            throw;
        }
    }

    internal void Launch()
    {
        if (launched || !file.CanRead) throw new InvalidOperationException("Instalador indisponível.");
        using var process = Process.Start(new ProcessStartInfo(file.Name) { UseShellExecute = true });
        launched = process != null;
        if (!launched) throw new InvalidOperationException("O instalador não abriu.");
    }

    internal static void Cleanup()
    {
        try
        {
            var root = new DirectoryInfo(Root);
            var folder = new DirectoryInfo(Path.Combine(root.FullName, "Updates"));
            if (!root.Exists || root.Attributes.HasFlag(FileAttributes.ReparsePoint)
                || !folder.Exists || folder.Attributes.HasFlag(FileAttributes.ReparsePoint)) return;
            foreach (var old in folder.EnumerateFiles("VideoNR-*.exe"))
            {
                if (!old.Attributes.HasFlag(FileAttributes.ReparsePoint) && old.LastWriteTimeUtc < DateTime.UtcNow.AddDays(-1)
                    && Guid.TryParseExact(Path.GetFileNameWithoutExtension(old.Name)[8..], "N", out _))
                    Delete(old.FullName);
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    internal static void Delete(string path)
    {
        try { File.Delete(path); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    public void Dispose()
    {
        file.Dispose();
        if (!launched) Delete(file.Name);
    }
}
