using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using VideoNR.Models;
using VideoNR.Services;

namespace VideoNR;

public partial class Editor
{
    private readonly string previewFolder = Path.Combine(Path.GetTempPath(), $"VideoNR-preview-{Guid.NewGuid():N}");
    private readonly Dictionary<string, (string Path, DateTime Stamp)> proxies = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, byte[]> waveforms = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<(string Path, long StartMs, long EndMs, int WidthPx), StreamGeometry> waveformGeometryCache = new();
    private readonly List<string> stalePreviewFiles = [];
    private CancellationTokenSource? waveCancellation;
    private string? previewPath;
    private bool usingProxy;

    private string PlaybackPath(string source)
    {
        if (proxies.TryGetValue(source, out var p) && File.Exists(p.Path) &&
            File.Exists(source) && File.GetLastWriteTimeUtc(source) == p.Stamp)
            return p.Path;
        return source;
    }

    private async void ProxyClick(object sender, RoutedEventArgs e)
    {
        if (busy) return;
        var path = SelectedSegment?.SourcePath ?? clip?.Path;
        if (path == null) return;
        Pause();
        SweepStalePreviewFiles();
        if (proxies.Remove(path, out var old))
        {
            if (usingProxy && string.Equals(loadedMediaPath, path, StringComparison.OrdinalIgnoreCase))
            {
                Player.Close();
                Player.Source = null;
                ready = false;
                usingProxy = false;
            }
            if (string.Equals(loadedMediaPath, path, StringComparison.OrdinalIgnoreCase))
                loadedMediaPath = null;
            SyncTimelinePlaybackToPlayhead();
            TryRemoveMedia(old.Path);
            Status.Text = "Prévia com o arquivo original.";
            UpdateControls();
            return;
        }
        await RunExportTask("Preparando proxy de edição…", async token =>
        {
            Directory.CreateDirectory(previewFolder);
            var output = Path.Combine(previewFolder, $"{Guid.NewGuid():N}.mp4");
            var stamp = File.GetLastWriteTimeUtc(path);
            await Task.Run(() => VideoConcatenator.MakeProxy(path, output,
                p => ReportSequenceProgress("Criando proxy", p), token), token);
            token.ThrowIfCancellationRequested();
            proxies[path] = (output, stamp);
            if (string.Equals(loadedMediaPath, path, StringComparison.OrdinalIgnoreCase))
                loadedMediaPath = null;
            SyncTimelinePlaybackToPlayhead();
            Status.Text = "Proxy ativo para edição. A exportação usa o original.";
        });
    }

    private void ClearPreviewCaches()
    {
        waveCancellation?.Cancel();
        waveforms.Clear();
        waveformGeometryCache.Clear();
        foreach (var entry in proxies.Values)
            TryRemoveMedia(entry.Path);
        proxies.Clear();
        SweepStalePreviewFiles();
        TryDeleteDirectory(previewFolder);
    }

    private void RemovePreviewCacheFor(string path)
    {
        if (proxies.Remove(path, out var old))
        {
            if (usingProxy && string.Equals(loadedMediaPath, path, StringComparison.OrdinalIgnoreCase))
            {
                Player.Close();
                Player.Source = null;
                ready = false;
                usingProxy = false;
                loadedMediaPath = null;
            }
            TryRemoveMedia(old.Path);
        }
        if (waveforms.Remove(path))
            waveformGeometryCache.Clear();
    }

    private void ToggleWaveforms(object sender, RoutedEventArgs e)
    {
        DrawTimeline();
        _ = ReadWaveformsAsync();
    }

    private async Task ReadWaveformsAsync()
    {
        waveCancellation?.Cancel();
        if (!WaveMenu.IsChecked) return;
        using var work = CancellationTokenSource.CreateLinkedTokenSource(lifetimeCts.Token);
        waveCancellation = work;
        try
        {
            foreach (var path in clips.Select(c => c.Path).Distinct(StringComparer.OrdinalIgnoreCase).ToArray())
            {
                if (waveforms.ContainsKey(path)) continue;
                if (FindClipByPath(path) is null) continue;
                try
                {
                    var data = await Task.Run(() => AudioPeaks.Read(path, work.Token), work.Token);
                    work.Token.ThrowIfCancellationRequested();
                    if (FindClipByPath(path) is null) continue;
                    waveforms[path] = data;
                    waveformGeometryCache.Clear();
                    DrawTimeline();
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Runtime.InteropServices.COMException or OverflowException)
                {
                    Status.Text = $"Forma de onda indisponível para {Path.GetFileName(path)}.";
                }
            }
        }
        catch (OperationCanceledException) { }
        finally { if (waveCancellation == work) waveCancellation = null; }
    }

    private void DrawWaveform(Grid parent, TimelineSegment segment, double width, Brush brush)
    {
        if (!WaveMenu.IsChecked || width < 12 || !waveforms.TryGetValue(segment.SourcePath, out var data)
            || data.Length == 0 || segment.Duration <= 0) return;
        var widthPx = (int)Math.Round(width);
        var key = (segment.SourcePath.ToUpperInvariant(),
            (long)Math.Round(segment.SourceStart * 1000),
            (long)Math.Round(segment.SourceEnd * 1000),
            widthPx);
        if (!waveformGeometryCache.TryGetValue(key, out var geometry))
        {
            if (waveformGeometryCache.Count >= 2048) waveformGeometryCache.Clear();
            var bins = Math.Max(1, (int)Math.Min(2048, width / 2));
            geometry = new StreamGeometry();
            using (var pen = geometry.Open())
            {
                for (var i = 0; i < bins; ++i)
                {
                    var start = (int)((segment.SourceStart + segment.Duration * i / bins) * AudioPeaks.PerSecond);
                    var end = (int)((segment.SourceStart + segment.Duration * (i + 1) / bins) * AudioPeaks.PerSecond);
                    if (start >= data.Length) break;
                    var peak = data[start];
                    for (int j = start + 1; j < Math.Min(end, data.Length); j++) peak = Math.Max(peak, data[j]);
                    double height = peak / 255d * 15;
                    pen.BeginFigure(new Point(i * width / bins, 16 - height), false, false);
                    pen.LineTo(new Point(i * width / bins, 16 + height), true, false);
                }
            }
            geometry.Freeze();
            waveformGeometryCache[key] = geometry;
        }
        var wave = new System.Windows.Shapes.Path { Data = geometry, Stroke = brush, StrokeThickness = 1,
            Opacity = .42, Stretch = Stretch.None, IsHitTestVisible = false, Height = 32, VerticalAlignment = VerticalAlignment.Bottom };
        Grid.SetRow(wave, 1);
        parent.Children.Add(wave);
    }

    private void TryRemoveMedia(string? path)
    {
        if (path == null) return;
        try { File.Delete(path); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            if (!stalePreviewFiles.Contains(path, StringComparer.OrdinalIgnoreCase))
                stalePreviewFiles.Add(path);
        }
    }

    private void SweepStalePreviewFiles()
    {
        for (int i = stalePreviewFiles.Count - 1; i >= 0; i--)
        {
            var path = stalePreviewFiles[i];
            if (!File.Exists(path)) { stalePreviewFiles.RemoveAt(i); continue; }
            try { File.Delete(path); stalePreviewFiles.RemoveAt(i); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        }
    }

    private void EndPreview()
    {
        if (previewPath == null) return;
        var path = previewPath;
        previewPath = null;
        SamplePlayer.Stop();
        SamplePlayer.Close();
        SamplePlayer.Source = null;
        SampleHost.Visibility = Visibility.Collapsed;
        SampleButton.Content = "Prévia NR";
        TryRemoveMedia(path);
        SweepStalePreviewFiles();
        UpdateVideoTag();
    }

    private void SampleEnded(object sender, RoutedEventArgs e)
    {
        if (previewPath == null) return;
        SamplePlayer.Position = TimeSpan.Zero;
        SamplePlayer.Play();
    }

    private void SampleFailed(object sender, ExceptionRoutedEventArgs e)
    {
        EndPreview();
        Status.Text = "O Windows não conseguiu reproduzir a prévia.";
    }

    private async void SampleClick(object sender, RoutedEventArgs e)
    {
        if (previewPath != null) { EndPreview(); return; }
        if (busy || sequence.LocateCompositionAt(timelinePosition) is not { } slice ||
            !TryGetPrintContext(GetEffectiveNrProfile(slice.Segment), out var adapter, out var engine, out var layers)) return;
        Pause();
        SweepStalePreviewFiles();
        var position = timelinePosition;
        var start = slice.SourceStart + Math.Max(0, position - slice.TimelineStart);
        if (start >= slice.SourceEnd - .001) start = Math.Max(slice.SourceStart, slice.SourceEnd - 3);
        var end = Math.Min(slice.SourceEnd, start + 3);
        await RunExportTask("Preparando prévia NR…", async token =>
        {
            Directory.CreateDirectory(previewFolder);
            var file = Path.Combine(previewFolder, $"{Guid.NewGuid():N}.mp4");
            var request = new ExportRequest(adapter, engine, slice.Segment.SourcePath, file,
                start, end, "h264", Model, layers);
            await exporter.ExportAsync(request, value => ReportSequenceProgress("Prévia NR", value), token);
            if (timelinePosition != position || playing || token.IsCancellationRequested)
            {
                TryRemoveMedia(file);
                return;
            }
            previewPath = file;
            SampleHost.Visibility = Visibility.Visible;
            SamplePlayer.IsMuted = Player.IsMuted;
            SamplePlayer.Source = new Uri(file);
            SamplePlayer.Play();
            SampleButton.Content = "Parar prévia";
            UpdateVideoTag();
            Status.Text = $"Prévia NR em loop • {end - start:0.##} s do trecho atual.";
        });
    }
}
