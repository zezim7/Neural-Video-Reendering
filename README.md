# Video NR

**English** · [Português (BR)](README.pt-BR.md) · [简体中文](README.zh-CN.md)

Video editor for Windows 11 x64. Arrange clips on up to six tracks, apply neural rendering on the GPU, and export MP4 files. Each portable package includes the Veyra engine for the selected GPU vendor.

![Two-track timeline with playhead and trim controls](docs/screenshots/editor-timeline.png)

## Editing and export

Drag clips from the library onto the timeline. The highest visible track with an enabled segment wins each overlap. Playback and sequence export skip gaps. Lock a track to protect its contents. Split at the playhead, drag an edge, or enter source times in `HH:MM:SS.mmm`.

| Mode in the editor | Output |
| --- | --- |
| Sequência | One MP4 of the visible edit. When joining segments, the first sets the frame size. Other aspect ratios are letterboxed. The first audio track of each part is joined as stereo AAC. |
| Trechos | One MP4 per enabled segment on visible tracks, including covered segments. Each keeps its source trim and NR settings. |
| Originais | One MP4 per full library file with the global NR profile. |

The global profile supports four layers with individual resolution, intensity, tone and structure. Select a segment to override that profile. AMD neural processing is capped at 1080p internally, including the Native and 1440p options.

## Projects and playback in the development build

These changes are on `main` and are not included in v1.4.0.

- Use **Projeto** to save a `.vnr` file with media paths, tracks, edits, NR profiles and export settings. Keep the source videos. If you move one, locate it when reopening the project and save again.
- Edits schedule a recovery copy after three seconds. After an interruption, launch the editor without arguments to recover your work. Undo restores the library after clearing or removing media.
- **Prévia NR** renders up to three seconds from the playhead within the visible cut. In **Projeto**, enable waveforms or create a temporary editing proxy up to 1280 × 720 for the selected clip. Exports use the source videos.
- Check the suggested NR model against your GPU and installed engine. Choose automatic quality or a bitrate from 6 to 200 Mbps. The fixed-bitrate size estimate excludes audio. The editor estimates remaining time during export.
- When switching between AMD and NVIDIA, uninstall the previous package before reusing its folder.

## Video frames and stills

Press `P` for the current frame, `Ctrl+Shift+P` for a screen region, or `Ctrl+V` to paste. You can also open a still image. Frame stepping uses the source presentation timestamps available through Windows and supports variable frame rates.

**Sem NR** and **NR** use the same engine and output encoding for comparison. Still images enter as one uncompressed YUV frame, fitted within 4096 × 2304, with transparency composited over black. Inspect at 100%, copy the result, or save as PNG or JPEG.

![Viewer controls illustrated with the same test chart on both sides](docs/screenshots/print-preview.png)

## Download & Quick Start

1. Download the installer or portable package for your GPU from [Releases](https://github.com/zezim7/Neural-Video-Reendering/releases/latest):
   - **Windows Installer (recommended):**
     - `VideoNR-NVIDIA-Setup-win-x64.exe` — NVIDIA RTX GPUs
     - `VideoNR-AMD-Setup-win-x64.exe` — AMD Radeon RX 7000 / 9000 GPUs
   - **Portable (ZIP):**
     - `VideoNR-NVIDIA-win64.zip` — NVIDIA RTX GPUs
     - `VideoNR-AMD-win64.zip` — AMD Radeon RX 7000 / 9000 GPUs
2. Run the `.exe` installer and follow the setup wizard, or extract the portable ZIP into a writable folder and launch `VideoNR.exe`.

### Updates in the development build

Select **Verificar atualizações** in the status bar to check GitHub. For an installed AMD or NVIDIA package, select **Baixar instalador**. Video NR verifies the SHA-256 checksum before offering **Fechar e instalar**. Save your edits when prompted and follow the setup wizard. For a portable copy, use **Ver no GitHub** to find the ZIP for your GPU.

## Requirements & Supported GPUs

- **OS:** Windows 11 x64 with up-to-date GPU drivers.

| NR Mode | Supported GPUs | Package |
| :--- | :--- | :--- |
| **NVIDIA Original** | RTX 50 series | `VideoNR-NVIDIA-win64.zip` |
| **SF310.9.16 (Performance / Legacy)** | RTX 20–50 series | `VideoNR-NVIDIA-win64.zip` |
| **AMD Small / Original** *(experimental)* | Radeon RX 7000 & RX 9000 | `VideoNR-AMD-win64.zip` |

> [!NOTE]
> AMD modes require the HIP runtime and are experimental in this editor.
> Preview and timestamp access depend on the codecs installed in Windows. Export uses the engine’s own decoder.

## Keyboard Shortcuts

### Main Editor

| Shortcut | Action |
| :--- | :--- |
| `Space` or click video | Play / Pause |
| `,` / `.` | Step back / forward by presentation timestamp |
| `←` / `→` | Seek −1s / +1s |
| `Shift` + `←` / `→` | Seek −5s / +5s |
| `I` / `O` | Mark trim start / end at current position |
| `M` | Mute / Unmute preview audio |
| `Q` | Toggle queue drawer |
| `P` | Render current video frame with NR |
| `Ctrl` + `Shift` + `P` | Screen capture print with NR |
| `Ctrl` + `V` | Paste clipboard image for NR |
| `Ctrl` + `O` | Open video files |
| `Ctrl+Shift+O` | Open a project |
| `Ctrl+S` | Save the project |
| `Ctrl+Shift+S` | Save the project as |
| `C` / `S` | Split at the playhead |
| `Ctrl+D` / `E` | Duplicate / enable or disable the selected segment |
| `G` / `F` | Close gaps on unlocked tracks / fit timeline to view |
| `Delete` | Remove the selected segment. With focus in the library, remove the library item. |
| `Shift+Delete` | Remove the segment and close the gap on its track |
| `Ctrl+Z` / `Ctrl+Y` or `Ctrl+Shift+Z` | Undo / redo |

### Print Preview (`NR`)

| Shortcut / Gesture | Action |
| :--- | :--- |
| `1` / `2` | Switch between Fit and `100%` (1:1) zoom |
| Double-click or `Ctrl` + Wheel | Toggle Fit / `100%` centered on cursor |
| Middle-drag, or Left-drag (`NR` / `Sem NR` / `Space` held) | Pan image while zoomed to `100%` |
| `←` / `→` (`Shift` + `←` / `→`) | Nudge split divider ±2% (±10%) in Compare mode |
| `Ctrl` + `C` | Copy rendered image to clipboard |
| `Ctrl` + `S` | Save rendered image as PNG |
| `Esc` | Close preview |

## Build & Test

### Prerequisites
- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)
- **MSVC x64** (`cl.exe`, via *Developer PowerShell for VS*) or **MinGW-w64 `g++`** with C++20 support
- **Python 3.11+** *(only required to assemble offline packages)*
- **[Inno Setup 6](https://jrsoftware.org/isinfo.php)** *(only required to build `.exe` installers)*

### Commands

```powershell
# Run unit tests
dotnet run --project Tests/VideoNR.Tests.csproj
dotnet run --project Tests.Windows/VideoNR.WindowsTests.csproj

# On a supported GPU, verify an extracted package and save the test chart, both renders, the trimmed MP4 and layer settings
dotnet run --project Tests.Windows/VideoNR.WindowsTests.csproj -- --verify-package C:\VideoNR .\results

# Build the editor (build/VideoNR.exe) and native adapter (build/Engine.exe)
./Build.ps1

# Build self-contained and package portable ZIPs and Windows installers (.exe) into dist/
./Build.ps1 -SelfContained
python scripts/package-windows.py --vendor NVIDIA --stage-dir dist/stage
./installer/build-installer.ps1 -Vendor NVIDIA
python scripts/package-windows.py --vendor AMD --stage-dir dist/stage
./installer/build-installer.ps1 -Vendor AMD
```

GitHub Actions builds the NVIDIA and AMD packages in parallel for `v*` tags, checks the executables, generates checksums and opens both ZIPs before publishing. Manual runs also test installation, repair, GPU vendor conflicts and uninstall. Apply the `test-installers` label to a pull request to run these checks on the current commit without uploading package artifacts. Remove and reapply the label to test again.

### Repository Structure

```text
├── App/                        # .NET 8 WPF application
│   ├── Assets/                 # Multi-resolution application icon
│   ├── Helpers/                # DWM dark mode and window chrome helpers
│   ├── Imaging/                # GDI screen capture, WIC I/O, video thumbnails & FPS probing
│   ├── Models/                 # ClipItem, NrLayer, TimelineSequence, TimelineSegment, TimelineHistory
│   ├── Services/               # EngineLocator, VideoExporter, PrintProcessor, MediaFoundationFrameCodec, MediaFoundationInterop, RawImage, SettingsStore
│   ├── Themes/                 # Shared Fluent darkroom styles and tokens
│   ├── Editor.xaml             # Main window layout
│   ├── Editor.xaml.cs          # Window chrome, queue, presets, shortcuts
│   ├── Editor.Playback.cs      # Player, time ruler, trim, scrubbing & presentation-timestamp stepping
│   ├── Editor.Export.cs        # Batch export and NR print workflows
│   ├── Editor.Project.cs       # Project files and recovery
│   ├── Editor.Preview.cs       # NR samples, proxies and waveforms
│   ├── PrintPreviewWindow.*    # Interactive before/after & 1:1 pan/zoom inspection modal
│   └── ScreenCaptureOverlay.*  # Multi-monitor region capture overlay
├── Engine.cpp                  # Native C++20 shared-memory adapter (supports --max-frames)
├── Tests/                      # Unit tests (.NET 8)
├── docs/screenshots/           # Application screenshots
├── scripts/                    # Automated Windows portable ZIP packager
└── Build.ps1                   # Windows build script
```

## License

Licensed under [GPL-3.0](LICENSE.txt). See [DEPENDENCIAS.md](DEPENDENCIAS.md) for third-party components and notices bundled in the portable packages.
