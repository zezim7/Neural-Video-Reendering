using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Threading;
using System.Windows.Controls.Primitives;
using Microsoft.Win32;
using VideoNR.Models;
using VideoNR.Services;

namespace VideoNR;

public partial class Editor
{
    private const string ProjectFilter = "Projeto Video NR|*.vnr";
    private string? projectFile;
    private bool projectDirty, applyingProject;
    private bool nrGesture, draggingSlider;
    private readonly DispatcherTimer recoveryTimer = new() { Interval = TimeSpan.FromSeconds(3) };
    private readonly DispatcherTimer gestureTimer = new() { Interval = TimeSpan.FromMilliseconds(450) };
    private readonly string recoveryFile;
    private string? recoveredFrom;
    private int Quality => QualityPicker.SelectedItem is QualityOption option ? option.Mbps : 0;
    private sealed record QualityOption(int Mbps)
    {
        public override string ToString() => Mbps == 0 ? "Automática" : $"{Mbps} Mbps";
    }

    private void ConfigureProject(UserSettings saved)
    {
        QualityPicker.ItemsSource = ExportQuality.Choices.Select(v => new QualityOption(v)).ToList();
        QualityPicker.SelectedIndex = Math.Max(0, Array.IndexOf(ExportQuality.Choices, saved.BitrateMbps));
        history.Changed += () => { EndGesture(); MarkChanged(); };
        gestureTimer.Tick += (_, _) => EndGesture();
        LayerCards.AddHandler(Thumb.DragStartedEvent,
            new DragStartedEventHandler((_, _) => { EndGesture(); draggingSlider = true; }), true);
        LayerCards.AddHandler(Thumb.DragCompletedEvent,
            new DragCompletedEventHandler((_, _) => { draggingSlider = false; EndGesture(); }), true);
        recoveryTimer.Tick += (_, _) =>
        {
            recoveryTimer.Stop();
            if (!projectDirty) return;
            if (!WriteDocument(recoveryFile)) recoveryTimer.Start();
            else if (recoveredFrom != null) { DeleteRecovery(recoveredFrom); recoveredFrom = null; }
        };
        QualityPicker.SelectionChanged += (_, _) => { MarkChanged(); RefreshEstimate(); };
        H264Radio.Checked += (_, _) => MarkChanged();
        HevcRadio.Checked += (_, _) => MarkChanged();
    }

    private void EndGesture()
    {
        gestureTimer.Stop();
        nrGesture = false;
    }

    private void RecordNrEdit()
    {
        if (syncingNrUi || applyingProject || !IsLoaded) return;
        if (!nrGesture) history.PushUndo(sequence, selectedSegmentId);
        nrGesture = true;
        gestureTimer.Stop();
        if (!draggingSlider) gestureTimer.Start();
        UndoButton.IsEnabled = !busy;
        RedoButton.IsEnabled = false;
        MarkChanged();
    }

    private void MarkChanged()
    {
        if (applyingProject || !IsLoaded) return;
        if (!projectDirty && projectFile == null && clips.Count == 0 && sequence.IsEmpty && !history.CanUndo) return;
        EndPreview();
        projectDirty = true;
        if (!recoveryTimer.IsEnabled) recoveryTimer.Start();
        RefreshProjectName();
    }

    private void RefreshProjectName()
    {
        var label = projectFile == null ? "Sem título" : Path.GetFileName(projectFile);
        Title = $"{label}  —  Video NR" + (projectDirty ? " *" : "");
        ProjectTitle.Text = label + (projectDirty ? " *" : "");
        ProjectButton.ToolTip = Title;
    }

    private void SetGlobal(SegmentNrProfile p)
    {
        globalNrEnabled = p.NrEnabled;
        globalLayersBackup = p.Layers.ToList();
    }

    private SegmentNrProfile SavedGlobal() => new(globalNrEnabled, globalLayersBackup.ToList());

    internal bool WriteDocument(string path)
    {
        try
        {
            if (!string.Equals(Path.GetExtension(path), ".vnr", StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Use a extensão .vnr para salvar a montagem.");
            if (IsSourcePath(Path.GetFullPath(path))) throw new IOException("Escolha um caminho diferente da origem.");
            var model = ProjectDocument.Capture(clips, sequence, GetGlobalNrProfile(), Model,
                HevcRadio.IsChecked == true, EditedExportRadio.IsChecked == true ? 2 : IsBatchExportMode ? 1 : 0, Quality);
            ProjectStore.Save(path, model);
            return true;
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or JsonException or ArgumentException)
        {
            Status.Text = $"Falha ao salvar projeto. {ex.Message}";
            return false;
        }
    }

    private bool SaveProject(bool copy)
    {
        var target = projectFile;
        if (copy || target == null)
        {
            var dialog = new SaveFileDialog { Title = "Salvar projeto", Filter = ProjectFilter,
                DefaultExt = ".vnr", FileName = Path.GetFileName(target) ?? "Montagem.vnr" };
            if (dialog.ShowDialog(this) != true) return false;
            target = dialog.FileName;
        }
        if (!WriteDocument(target)) return false;
        projectFile = target;
        FinishRecovery();
        RefreshProjectName();
        Status.Text = $"Projeto salvo em {target}";
        return true;
    }

    private static void DeleteRecovery(string? path)
    {
        if (path == null) return;
        try { File.Delete(path); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    private void FinishRecovery()
    {
        recoveryTimer.Stop();
        EndGesture();
        projectDirty = false;
        DeleteRecovery(recoveryFile);
        DeleteRecovery(recoveredFrom);
        recoveredFrom = null;
    }

    private bool ConfirmCloseProject()
    {
        if (!projectDirty || settingsPath != null) return true;
        return MessageBox.Show(this, "Salvar as alterações da montagem antes de continuar?",
            "Projeto modificado", MessageBoxButton.YesNoCancel, MessageBoxImage.Question,
            MessageBoxResult.Yes) switch
        {
            MessageBoxResult.Yes => SaveProject(false),
            MessageBoxResult.No => true,
            _ => false
        };
    }

    private void OfferRecovery()
    {
        if (settingsPath != null) return;
        try
        {
            var folder = new DirectoryInfo(Path.GetDirectoryName(recoveryFile)!);
            if (!folder.Exists) return;
            foreach (var f in folder.GetFiles("*.vnr").OrderByDescending(f => f.LastWriteTimeUtc))
            {
                if (int.TryParse(f.Name.Split('-')[0], out var id) && IsAlive(id)) continue;
                var answer = MessageBox.Show(this, $"Recuperar a montagem de {f.LastWriteTime:g}?\nEscolha Não para descartar a cópia ou Cancelar para decidir depois.",
                    "Recuperação de projeto", MessageBoxButton.YesNoCancel, MessageBoxImage.Question);
                if (answer == MessageBoxResult.No) { DeleteRecovery(f.FullName); continue; }
                if (answer == MessageBoxResult.Yes) LoadProject(f.FullName, true);
                break;
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Status.Text = e.Message; }
    }

    private static bool IsAlive(int id)
    {
        try { using var process = System.Diagnostics.Process.GetProcessById(id); return !process.HasExited; }
        catch (ArgumentException) { return false; }
    }

    private string? LocateMissing(string missing)
    {
        var dialog = new OpenFileDialog { Title = $"Localizar vídeo • {Path.GetFileName(missing)}", Filter = VideoFilter };
        return dialog.ShowDialog(this) == true ? dialog.FileName : null;
    }

    internal void LoadProject(string path, bool recovering = false)
    {
        if (busy) return;
        // Confirm before reading the current document so a requested save is not lost on reload.
        bool reloadingCurrent = string.Equals(projectFile, path, StringComparison.OrdinalIgnoreCase);
        if (reloadingCurrent && !ConfirmCloseProject()) return;
        ProjectDocument doc;
        var relinked = false;
        try
        {
            doc = ProjectStore.Read(path, missing =>
            {
                relinked = true;
                return LocateMissing(missing);
            });
        }
        catch (OperationCanceledException) { return; }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException or JsonException or NotSupportedException)
        {
            Status.Text = $"Não foi possível abrir o projeto. {e.Message}";
            return;
        }
        if (!reloadingCurrent && !ConfirmCloseProject()) return;
        applyingProject = true;
        try
        {
            UnloadMedia();
            waveCancellation?.Cancel();
            waveforms.Clear();
            proxies.Clear();
            TryDeleteDirectory(previewFolder);
            EndGesture();
            FinishRecovery();
            history.Clear();
            clips.Clear();
            sourceColors.Clear();
            sequence.RestoreSnapshot(doc.Snapshot());
            foreach (var media in doc.Library)
            {
                var item = new ClipItem(media.Path) { Duration = media.Duration };
                clips.Add(item);
                GetColorIndexForSource(media.Path);
                _ = HydrateThumbnailAsync(item);
            }
            editingSegmentScope = false;
            GlobalScopeRadio.IsChecked = true;
            if (WaveMenu.IsChecked) _ = ReadWaveformsAsync();
            SetGlobal(doc.Global);
            NrVersion.SelectedIndex = Array.FindIndex(NrLayer.Models, m => m.Tag == doc.Model);
            QualityPicker.SelectedIndex = Array.IndexOf(ExportQuality.Choices, doc.Mbps);
            (doc.Hevc ? HevcRadio : H264Radio).IsChecked = true;
            (doc.Mode == 2 ? EditedExportRadio : doc.Mode == 1 ? BatchExportRadio : SequenceExportRadio).IsChecked = true;
            timelinePosition = 0;
            selectedSegmentId = sequence.Segments.FirstOrDefault()?.Id;
            Queue.SelectedIndex = clips.Count == 0 ? -1 : 0;
            FitTimelineToViewport(true);
            SyncAfterSequenceMutation();
            ShowWorkspace();
            projectFile = recovering ? null : path;
            recoveredFrom = recovering ? path : null;
            Status.Text = recovering ? "Montagem recuperada. Salve o projeto." : $"Projeto aberto • {Path.GetFileName(path)}";
        }
        finally { applyingProject = false; }
        if (recovering || relinked) MarkChanged();
        RefreshProjectName();
    }

    private void OpenProjectClick(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Title = "Abrir projeto", Filter = ProjectFilter };
        if (dialog.ShowDialog(this) == true) LoadProject(dialog.FileName);
    }

    private void SaveProjectClick(object sender, RoutedEventArgs e) => SaveProject(false);
    private void SaveProjectAsClick(object sender, RoutedEventArgs e) => SaveProject(true);
}
