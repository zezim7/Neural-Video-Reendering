using System.IO;
using System.Text.Json;
using VideoNR.Models;

namespace VideoNR.Services;

internal sealed record ProjectMedia(string Path, double Duration);
internal sealed record ProjectTrack(bool Visible, bool Locked);
internal sealed record ProjectCut(Guid Id, int Media, int Track, double Start, double In, double Out,
    bool Enabled, bool Local, SegmentNrProfile? Profile);
internal sealed record ProjectDocument(int Version, ProjectMedia[] Library, ProjectTrack[] Tracks,
    ProjectCut[] Cuts, SegmentNrProfile Global, string Model, bool Hevc, int Mode, int Mbps)
{
    internal static ProjectDocument Capture(IList<ClipItem> clips, TimelineSequence sequence,
        SegmentNrProfile global, string model, bool hevc, int mode, int mbps)
    {
        var mediaList = new List<(string Path, double Duration)>(clips.Count);
        var ids = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in clips)
        {
            if (ids.ContainsKey(item.Path)) continue;
            ids[item.Path] = mediaList.Count;
            mediaList.Add((item.Path, Math.Max(0, double.IsFinite(item.Duration) ? item.Duration : 0)));
        }
        foreach (var seg in sequence.Segments)
        {
            if (!ids.TryGetValue(seg.SourcePath, out var mediaId))
            {
                mediaId = mediaList.Count;
                ids[seg.SourcePath] = mediaId;
                mediaList.Add((seg.SourcePath, Math.Max(0, Math.Max(seg.SourceDuration, seg.SourceEnd))));
            }
            else
            {
                var current = mediaList[mediaId];
                var required = Math.Max(current.Duration, Math.Max(seg.SourceDuration, seg.SourceEnd));
                if (required > current.Duration)
                    mediaList[mediaId] = (current.Path, required);
            }
        }
        return new(1,
            mediaList.Select(m => new ProjectMedia(m.Path, m.Duration)).ToArray(),
            sequence.Tracks.Select(t => new ProjectTrack(t.Visible, t.Locked)).ToArray(),
            sequence.Segments.Select(s =>
            {
                var mediaId = ids[s.SourcePath];
                var duration = mediaList[mediaId].Duration;
                var start = s.SourceStart;
                var end = s.SourceEnd;
                if (duration > 0 && end <= start)
                    (start, end) = TimelineSegment.ClampBounds(start, duration, duration);
                return new ProjectCut(s.Id, mediaId, s.TrackIndex,
                    s.TimelineStart, start, end, s.Enabled, s.UseCustomNr, s.CustomNr?.DeepClone());
            }).ToArray(),
            global.DeepClone(), model, hevc, mode, mbps);
    }

    internal TimelineStateSnapshot Snapshot() => new(
        Cuts.Select(c => new TimelineSegment(Library[c.Media].Path, Library[c.Media].Duration,
            c.In, c.Out, c.Media % 6, c.Enabled, c.Local, c.Profile, c.Id, c.Start, c.Track)).ToList(),
        Tracks.Select((t, index) => new TimelineTrackInfo(index, t.Visible, t.Locked)).ToList());

    internal void Validate()
    {
        static bool Valid(SegmentNrProfile? p) => p?.Layers is { Count: <= 4 } layers &&
            layers.All(l => l != null && l.ResolutionIndex >= 0 && l.ResolutionIndex < NrLayer.Resolutions.Length &&
                l.Intensity is >= 0 and <= 1 && l.Structure is >= 0 and <= 1 && l.Tone is >= 0 and <= 1);
        if (Version != 1 || Library is not { Length: <= 20000 } || Tracks is not { Length: >= 2 and <= TimelineSequence.MaxTracks }
            || Tracks.Any(t => t is null) || Cuts is not { Length: <= 100000 } || !Valid(Global)
            || Mode is < 0 or > 2 || !ExportQuality.Choices.Contains(Mbps) || !NrLayer.Models.Any(m => m.Tag == Model))
            throw new InvalidDataException("Formato ou versão de projeto inválida.");
        var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var m in Library)
            if (m is null || string.IsNullOrWhiteSpace(m.Path) || m.Duration is not (>= 0 and <= 31536000) || !paths.Add(m.Path))
                throw new InvalidDataException("Biblioteca inválida ou duplicada.");
        var ids = new HashSet<Guid>();
        foreach (var c in Cuts)
            if (c is null || !ids.Add(c.Id) || c.Id == Guid.Empty || c.Track < 0 || c.Track >= Tracks.Length ||
                c.Media < 0 || c.Media >= Library.Length || c.Start is not (>= 0 and <= 31536000) ||
                !double.IsFinite(c.In) || !double.IsFinite(c.Out) ||
                c.In < 0 || c.Out < c.In || c.Out > Library[c.Media].Duration + 0.00001 ||
                (Library[c.Media].Duration > 0 && c.Out <= c.In) ||
                ((c.Local || c.Profile != null) && !Valid(c.Profile)))
                throw new InvalidDataException("Trecho ou perfil de NR inválido.");
    }
}

internal static class ProjectStore
{
    internal static void Save(string file, ProjectDocument doc)
    {
        doc.Validate();
        var directory = Path.GetDirectoryName(Path.GetFullPath(file))!;
        Directory.CreateDirectory(directory);
        var relative = doc with { Library = doc.Library.Select(m =>
            m with { Path = Path.GetRelativePath(directory, m.Path) }).ToArray() };
        var temp = Path.Combine(directory, $".{Guid.NewGuid():N}.tmp");
        try
        {
            using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                JsonSerializer.Serialize(stream, relative);
                stream.Flush(true);
            }
            File.Move(temp, file, true);
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }

    internal static ProjectDocument Read(string file, Func<string, string?> relink)
    {
        var dir = Path.GetDirectoryName(Path.GetFullPath(file))!;
        using var stream = File.OpenRead(file);
        if (stream.Length > 64L * 1024 * 1024) throw new InvalidDataException("Projeto muito grande.");
        var doc = JsonSerializer.Deserialize<ProjectDocument>(stream) ?? throw new InvalidDataException("Projeto vazio.");
        doc.Validate();
        for (int i = 0; i < doc.Library.Length; i++)
        {
            var entry = doc.Library[i];
            var path = Path.GetFullPath(entry.Path, dir);
            if (!File.Exists(path)) path = relink(path) ?? throw new OperationCanceledException();
            if (!File.Exists(path)) throw new FileNotFoundException("Vídeo não encontrado.", path);
            doc.Library[i] = entry with { Path = Path.GetFullPath(path) };
        }
        doc.Validate();
        return doc;
    }
}
