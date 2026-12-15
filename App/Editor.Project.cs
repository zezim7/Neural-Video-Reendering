using System.ComponentModel;
using System.IO;
using System.Text.Json;
using System.Threading;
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
    private static readonly TimeSpan[] RecoveryRetryDelays =
    [
        TimeSpan.FromSeconds(3),
        TimeSpan.FromSeconds(15),
        TimeSpan.FromSeconds(60)
    ];
    private string? projectFile;
    private bool projectDirty, applyingProject;
    private bool nrGesture, draggingSlider;
    private int recoveryFailures;
    private readonly DispatcherTimer recoveryTimer = new() { Interval = RecoveryRetryDelays[0] };
    private readonly DispatcherTimer gestureTimer = new() { Interval = TimeSpan.FromMilliseconds(450) };
    private readonly string recoveryFile;
    private Mutex? recoveryMutex;
    private string? recoveredFrom;
    private int Quality => QualityPicker.SelectedItem is QualityOption option ? option.Mbps : 0;
    private sealed record QualityOption(int Mbps)
    {
        public override string ToString() => Mbps == 0 ? "Qualidade automática" : $"{Mbps} Mbps";
    }

    private static string RecoveryMutexName(string filePath) =>
        "VideoNR.Recovery." + Path.GetFileNameWithoutExtension(filePath);

    private void ConfigureProject(UserSettings saved)
    {
        try { recoveryMutex = new Mutex(false, RecoveryMutexName(recoveryFile)); }
        catch (Exception e) when (e is UnauthorizedAccessException or IOException or PlatformNotSupportedException) { }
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
            if (WriteDocument(recoveryFile, reportError: recoveryFailures == 0))
            {
                recoveryFailures = 0;
                recoveryTimer.Interval = RecoveryRetryDelays[0];
                if (recoveredFrom != null) { DeleteRecovery(recoveredFrom); recoveredFrom = null; }
            }
            else if (++recoveryFailures < RecoveryRetryDelays.Length)
            {
                recoveryTimer.Interval = RecoveryRetryDelays[recoveryFailures];
                recoveryTimer.Start();
            }
        };
        QualityPicker.SelectionChanged += (_, _) => { MarkChanged(); RefreshEstimate(); };
        H264Radio.Checked += (_, _) => MarkChanged();
        HevcRadio.Checked += (_, _) => MarkChanged();
    }

    private void DisposeRecoveryMutex()
    {
        recoveryMutex?.Dispose();
        recoveryMutex = null;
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
        if (recoveryFailures > 0)
        {
            recoveryFailures = 0;
            recoveryTimer.Interval = RecoveryRetryDelays[0];
        }
        if (!recoveryTimer.IsEnabled) recoveryTimer.Start();
        RefreshProjectName();
    }

    private void RefreshProjectName()
    {
        var label = projectFile == null ? "Sem título" : Path.GetFileName(projectFile);
        Title = $"Video NR · {label}" + (projectDirty ? " *" : "");
        ProjectButton.Content = projectDirty ? "Projeto * ▾" : "Projeto ▾";
        ProjectButton.ToolTip = Title;
    }

    private void SetGlobal(SegmentNrProfile p)
    {
        globalNrEnabled = p.NrEnabled;
        globalLayersBackup = p.Layers.ToList();
    }

    private SegmentNrProfile SavedGlobal() => new(globalNrEnabled, globalLayersBackup.ToList());

    internal bool WriteDocument(string path, bool reportError = true)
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
            if (reportError) Status.Text = $"Falha ao salvar projeto. {ex.Message}";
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
        recoveryFailures = 0;
        recoveryTimer.Interval = RecoveryRetryDelays[0];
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
                if (string.Equals(f.FullName, recoveryFile, StringComparison.OrdinalIgnoreCase) || IsRecoveryInUse(f))
                    continue;
                var answer = MessageBox.Show(this, $"Recuperar a montagem de {f.LastWriteTime:g}?\nEscolha Não para descartar a cópia ou Cancelar para decidir depois.",
                    "Recuperação de projeto", MessageBoxButton.YesNoCancel, MessageBoxImage.Question);
                if (answer == MessageBoxResult.No) { DeleteRecovery(f.FullName); continue; }
                if (answer == MessageBoxResult.Yes) LoadProject(f.FullName, true);
                break;
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or Win32Exception) { Status.Text = e.Message; }
    }

    internal static bool IsRecoveryInUse(FileInfo file)
    {
        try
        {
            if (Mutex.TryOpenExisting(RecoveryMutexName(file.Name), out var existing))
            {
                existing.Dispose();
                return true;
            }
        }
        catch (UnauthorizedAccessException) { return true; }
        catch (Exception e) when (e is WaitHandleCannotBeOpenedException or IOException or PlatformNotSupportedException) { }

        return int.TryParse(file.Name.Split('-')[0], out var id) && IsSameEditorProcess(id);
    }

    private static bool IsSameEditorProcess(int id)
    {
        if (id <= 0) return false;
        try
        {
            using var process = System.Diagnostics.Process.GetProcessById(id);
            if (process.HasExited) return false;
            using var current = System.Diagnostics.Process.GetCurrentProcess();
            return string.Equals(process.ProcessName, current.ProcessName, StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception e) when (e is ArgumentException or InvalidOperationException or Win32Exception) { return false; }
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
            ClearPreviewCaches();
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
            SelectQueueItemSilently(clips.FirstOrDefault());
            FitTimelineToViewport(true);
            SyncAfterSequenceMutation();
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
