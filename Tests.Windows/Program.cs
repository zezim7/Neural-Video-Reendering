using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using VideoNR;
using VideoNR.Services;
using VideoNR.Models;
using VideoNR.Imaging;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        if (args is ["--verify-package", var packageDir, var outputDir])
        {
            VerifyPackage(packageDir, outputDir);
            return;
        }
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        app.Resources.MergedDictionaries.Add(new ResourceDictionary
        {
            Source = new Uri("/VideoNR;component/Themes/Theme.xaml", UriKind.Relative)
        });
        var dir = Directory.CreateTempSubdirectory("VideoNR-WPF-").FullName;
        try
        {
            // Use the local start-screen artwork to exercise video decoding and thumbnails offline.
            var art = new BitmapImage();
            art.BeginInit();
            art.UriSource = new Uri("pack://application:,,,/VideoNR;component/Assets/Summit.jpg");
            art.DecodePixelWidth = 960;
            art.DecodePixelHeight = 540;
            art.EndInit();
            var chart = WpfImageBridge.FromBitmapSource(art);
            var source = Path.Combine(dir, "Alpes.mp4");
            VideoFixture.EncodeStillVideo(chart, source, 120, 30);
            var editor = new Editor(Path.Combine(dir, "settings.json")) { WindowState = WindowState.Normal };
            // Use an unscaled viewport so desktop size does not constrain the tested layout.
            var root = editor.RootGrid;
            // Keep (0, 0) at the top left even when the test window is larger than the compact view.
            root.HorizontalAlignment = HorizontalAlignment.Left;
            root.VerticalAlignment = VerticalAlignment.Top;
            editor.Content = null;
            editor.Content = new ScrollViewer
            {
                Content = root, HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden,
                VerticalScrollBarVisibility = ScrollBarVisibility.Hidden
            };
            root.Width = 1440;
            root.Height = 900;
            editor.Show();
            Snapshot(editor, "editor-empty.png");
            if (!editor.StartScreen.IsVisible || !editor.StartImportButton.IsEnabled)
                throw new InvalidOperationException("A abertura deve permitir importar vídeos.");
            editor.AddPaths([source], true, targetTrackIndex: 0);
            editor.AddPaths([source], true, targetTrackIndex: 1, dropTimelineSeconds: 1);
            editor.EditedExportRadio.IsChecked = true;
            if (editor.ExportButton.Content?.ToString() != "Exportar trechos (2)")
                throw new InvalidOperationException("O exportador deve oferecer os dois trechos.");
            editor.NrVersion.SelectedIndex = 3;
            if (editor.AmdResolutionHint.Visibility != Visibility.Visible)
                throw new InvalidOperationException("O limite de resolução AMD deve ficar visível.");
            editor.UpdateLayout();
            var layer = editor.LayerCards.Items.Cast<NrLayer>().Single();
            var chevron = Descendants(editor.LayerCards).OfType<TextBlock>().Single(t =>
                t.GetBindingExpression(TextBlock.TextProperty)?.ParentBinding.Path.Path == nameof(NrLayer.Chevron));
            layer.Expanded = true;
            editor.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
            if (chevron.Text != "▾") throw new InvalidOperationException("A seta deve acompanhar a camada expandida.");
            var settled = new DispatcherFrame();
            var waitUntil = DateTime.UtcNow.AddSeconds(6);
            var poll = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(150) };
            poll.Tick += (_, _) =>
            {
                if (editor.VideoPlaceholder.Visibility == Visibility.Collapsed || DateTime.UtcNow >= waitUntil)
                    settled.Continue = false;
            };
            poll.Start();
            Dispatcher.PushFrame(settled);
            poll.Stop();
            if (editor.StartScreen.IsVisible || !editor.Workspace.IsVisible || !editor.AdjustmentsPane.IsVisible
                || editor.QueuePane.IsVisible || editor.ExportPane.IsVisible)
                throw new InvalidOperationException("A edição deve abrir com ajustes e sem painéis extras.");
            Snapshot(editor, "editor-workspace.png");
            editor.ExportOptionsButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Snapshot(editor, "editor-export.png");
            if (editor.AdjustmentsPane.IsVisible || !editor.ExportButton.IsVisible || !editor.ExportPane.IsVisible)
                throw new InvalidOperationException("A exportação deve substituir os ajustes.");
            editor.CloseExportButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            editor.InspectorToggleButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            editor.UpdateLayout();
            if (editor.InspectorColumn.ActualWidth > 0)
                throw new InvalidOperationException("O monitor deve ocupar o espaço do inspetor fechado.");
            editor.InspectorToggleButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            root.Width = 1040;
            root.Height = 680;
            editor.QueueToggleButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Snapshot(editor, "editor-compact.png");
            if (!editor.QueuePane.IsVisible || editor.TimelineDeck.ActualWidth < root.ActualWidth - 1)
                throw new InvalidOperationException("A biblioteca não deve encurtar a montagem.");
            var sampleLeft = editor.SampleButton.TranslatePoint(new Point(0, 0), editor.MonitorPane).X;
            var stepRight = editor.StepForwardFrameButton.TranslatePoint(new Point(editor.StepForwardFrameButton.ActualWidth, 0), editor.MonitorPane).X;
            if (sampleLeft < stepRight || editor.TimeLabel.ActualWidth < editor.TimeLabel.DesiredSize.Width)
                throw new InvalidOperationException("Os comandos e o tempo devem caber na janela compacta.");
            root.Width = 1440;
            root.Height = 900;
            layer.Expanded = false;
            layer.Enabled = false;
            if (editor.PresetsGrid.IsEnabled || editor.SavePresetButton.IsEnabled)
                throw new InvalidOperationException("Predefinições exigem uma camada ativa.");
            layer.Enabled = true;
            editor.QueueToggleButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Snapshot(editor, "editor-timeline.png", editor.TimelineDeck);

            var preview = new PrintPreviewWindow(new PrintResult(chart, chart, false),
                "Quadro de teste", 1, "alpes", dir) { Owner = editor };
            preview.Show();
            if (preview.CompareRadio.IsChecked != true || preview.OriginalRadio.Content?.ToString() != "Sem NR")
                throw new InvalidOperationException("O comparador deve identificar a referência sem NR.");
            Snapshot(preview, "print-preview.png");
            preview.Close();
            var project = Path.Combine(dir, "Projeto de edição.vnr");
            if (!editor.WriteDocument(project)) throw new InvalidOperationException("Falha na gravação do projeto.");
            editor.ClearButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            if (editor.Queue.Items.Count != 0) throw new InvalidOperationException("Limpar manteve clipes.");
            editor.UndoButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            if (editor.Queue.Items.Count != 1 || editor.ExportButton.Content?.ToString() != "Exportar trechos (2)")
                throw new InvalidOperationException("Desfazer não restaurou a biblioteca e os cortes.");
            editor.ClearButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            editor.LoadProject(project);
            if (editor.Queue.Items.Count != 1 || editor.ExportButton.Content?.ToString() != "Exportar trechos (2)")
                throw new InvalidOperationException("O projeto não restaurou as duas faixas.");
            var control = editor.LayerCards.Items.Cast<NrLayer>().Single();
            var previous = control.Intensity;
            control.Intensity = .45;
            control.Intensity = .34;
            editor.UndoButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            if (editor.LayerCards.Items.Cast<NrLayer>().Single().Intensity != previous)
                throw new InvalidOperationException("O ajuste contínuo de NR deve ser desfeito em uma ação.");
            var second = Path.Combine(dir, "Segunda mídia.mp4");
            File.Copy(source, second);
            editor.AddPaths([second], true, targetTrackIndex: 0);
            editor.Queue.SelectedIndex = 0;
            editor.RemoveButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            if (editor.Queue.Items.Count != 1) throw new InvalidOperationException("Não removeu a primeira mídia.");
            editor.UndoButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            if (editor.Queue.Items.Count != 2 || editor.ExportButton.Content?.ToString() != "Exportar trechos (3)")
                throw new InvalidOperationException("Desfazer remoção perdeu uma origem ou seus trechos.");

            var recoveryDir = Path.Combine(dir, "Recovery");
            var dispatcherFrame = new DispatcherFrame();
            var timeout = DateTime.UtcNow.AddSeconds(10);
            var check = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
            check.Tick += (_, _) =>
            {
                if (DateTime.UtcNow >= timeout || Directory.Exists(recoveryDir) && Directory.GetFiles(recoveryDir, "*.vnr").Length > 0)
                    dispatcherFrame.Continue = false;
            };
            check.Start();
            Dispatcher.PushFrame(dispatcherFrame);
            check.Stop();
            var recovery = Directory.GetFiles(recoveryDir, "*.vnr").Single();
            var recovered = ProjectStore.Read(recovery, _ => null);
            if (recovered.Library.Length != 2 || recovered.Cuts.Length != 3)
                throw new InvalidOperationException("Recuperação automática desatualizada.");
            editor.Close();
            if (File.Exists(recovery)) throw new InvalidOperationException("Sobrou recuperação após fechar normalmente.");
            Console.WriteLine("Projeto, desfazer e recuperação automática verificados.");
            UpdateChecks.Run(dir, Snapshot);
        }
        finally
        {
            app.Shutdown();
            try { Directory.Delete(dir, true); } catch (IOException) { }
        }
    }

    private static void VerifyPackage(string packageDir, string outputDir)
    {
        var root = Path.GetFullPath(packageDir);
        var adapter = EngineLocator.FindAdapter(root) ?? throw new FileNotFoundException("Engine.exe ausente no pacote.");
        var vendor = new[] { "NVIDIA", "AMD" }.Single(v => EngineLocator.FindBundledEngine(v, root) is not null);
        var engine = EngineLocator.FindBundledEngine(vendor, root)!;
        var model = NrLayer.Models[NrLayer.InitialModelIndex(vendor == "NVIDIA" ? "sf-performance" : "amd-small", [vendor])];
        var folder = Directory.CreateDirectory(Path.Combine(outputDir, $"VideoNR-{Guid.NewGuid():N}")).FullName;
        var source = TestChart(640, 360);
        var layers = new[] { new NrLayer().Encode() };
        WpfImageBridge.SaveToFile(source, Path.Combine(folder, "input.png"), false);
        var exporter = new VideoExporter();
        var result = PrintProcessor.ProcessImageAsync(exporter, adapter, engine, source, model.Tag, layers,
            _ => { }, CancellationToken.None).GetAwaiter().GetResult();
        WpfImageBridge.SaveToFile(result.Original!, Path.Combine(folder, "without-NR.png"), false);
        WpfImageBridge.SaveToFile(result.Enhanced, Path.Combine(folder, "with-NR.png"), false);
        var clip = Path.Combine(folder, "input.mp4");
        VideoFixture.EncodeStillVideo(source, clip, 60, 60);
        var output = Path.Combine(folder, "cut.mp4");
        var request = new ExportRequest(adapter, engine, clip, output, .25, .75, "h264", model.Tag, layers);
        exporter.ExportAsync(request, _ => { }, CancellationToken.None).GetAwaiter().GetResult();
        var info = MediaFoundationFrameCodec.TryProbe(output);
        if (info is null || Math.Abs(info.DurationSeconds - .5) > .05)
            throw new InvalidOperationException("O trecho exportado deve durar meio segundo.");
        File.WriteAllText(Path.Combine(folder, "parameters.txt"), $"Model: {model.Tag}\nLayer: {layers[0]}\nTrim: 0.25–0.75 s\n");
        Console.WriteLine(folder);
    }

    private static IEnumerable<DependencyObject> Descendants(DependencyObject parent)
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            yield return child;
            foreach (var descendant in Descendants(child)) yield return descendant;
        }
    }

    private static void Snapshot(Window window, string name, FrameworkElement? element = null)
    {
        window.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
        window.UpdateLayout();
        var visual = window is Editor editor ? editor.RootGrid : (FrameworkElement)window.Content;
        var bitmap = new RenderTargetBitmap((int)Math.Ceiling(visual.ActualWidth),
            (int)Math.Ceiling(visual.ActualHeight), 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        BitmapSource capture = bitmap;
        if (element is not null)
        {
            var bounds = element.TransformToAncestor(visual).TransformBounds(new Rect(element.RenderSize));
            capture = new CroppedBitmap(bitmap, new Int32Rect((int)Math.Floor(bounds.Left),
                (int)Math.Floor(bounds.Top), (int)Math.Floor(bounds.Width), (int)Math.Floor(bounds.Height)));
        }
        var pixels = new byte[capture.PixelWidth * capture.PixelHeight * 4];
        capture.CopyPixels(pixels, capture.PixelWidth * 4, 0);
        if (pixels.Where((_, offset) => offset % 4 == 2).Max() < 120)
            throw new InvalidOperationException($"Captura de interface vazia: {name}");
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(capture));
        var folder = Directory.CreateDirectory("ui-snapshots");
        using var stream = File.Create(Path.Combine(folder.FullName, name));
        encoder.Save(stream);
    }

    private static RawImage TestChart(int width, int height)
    {
        uint[] bars = [0xbfbfbf, 0xbfbf00, 0x00bfbf, 0x00bf00, 0xbf00bf, 0xbf0000, 0x0000bf];
        var pixels = new byte[width * height * 4];
        for (var y = 0; y < height; y++)
        for (var x = 0; x < width; x++)
        {
            var band = bars[x * bars.Length / width];
            if (y >= height * 3 / 4)
                band = (uint)(x * 255 / (width - 1)) * 0x010101;
            var i = (y * width + x) * 4;
            pixels[i] = (byte)band;
            pixels[i + 1] = (byte)(band >> 8);
            pixels[i + 2] = (byte)(band >> 16);
            pixels[i + 3] = 255;
        }
        return new RawImage(pixels, width, height);
    }
}
