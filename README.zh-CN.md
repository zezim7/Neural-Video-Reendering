# Video NR

[English](README.md) · [Português (BR)](README.pt-BR.md) · **简体中文**

适用于 Windows 11 x64 的视频编辑器。可在最多六条轨道上剪辑、使用 GPU 进行神经渲染，并导出 MP4。每个便携包包含对应显卡厂商的 Veyra 引擎。

![双轨时间线、播放头与剪辑控件](docs/screenshots/editor-timeline.png)

## 时间线与导出

将视频从素材库拖到轨道上。重叠时，使用最上方可见轨道中已启用的片段。播放及序列导出会跳过空隙。锁定轨道可保护其内容。可在播放头位置切分、拖动片段边缘，或用 `HH:MM:SS.mmm` 输入源时间码。

| 界面选项 | 输出 |
| --- | --- |
| Sequência | 将可见剪辑导出为一个 MP4。拼接时以首段尺寸为准，其他宽高比通过黑边保留；每段的第一条音轨合成为立体声 AAC。 |
| Trechos | 可见轨道上每个已启用片段单独导出，包括被遮挡的片段，保留各自的裁剪范围与 NR 设置。 |
| Originais | 将素材库中的每个完整文件使用全局 NR 设置单独导出。 |

全局 NR 最多支持四层，每层分别设置分辨率、强度、色调和结构。选中片段可覆盖全局设置。AMD 内部神经处理分辨率上限为 1080p，选择原生或 1440p 时也适用。

## 开发版的项目与预览功能

以下功能已加入 `main` 分支，尚未包含在 v1.4.0 中。

- 使用 **Projeto** 将媒体路径、轨道、剪辑、NR 配置及导出设置保存到 `.vnr` 文件。请保留原始视频。移动视频后，在重新打开项目时指定新位置并再次保存。
- 编辑后约三秒会写入恢复副本。意外退出后，请直接启动编辑器以恢复项目。清空或移除视频后，撤销操作也会恢复媒体库。
- **Prévia NR** 从播放头开始渲染当前可见片段，最长三秒。在 **Projeto** 中可以显示音频波形，或为选中的片段创建最高 1280 × 720 的临时代理。导出时使用原始视频。
- 请根据显卡和已安装的引擎检查推荐的 NR 模型。可选择自动质量或 6 到 200 Mbps 的码率。固定码率下的大小估算不含音频。导出过程中会显示预计剩余时间。
- 在 AMD 和 NVIDIA 之间切换时，请先卸载旧版本再使用同一目录。

## 帧与静态图像

按 `P` 处理当前视频帧，按 `Ctrl+Shift+P` 截取屏幕区域，或按 `Ctrl+V` 粘贴图片。也可以打开图片文件。逐帧导航使用 Windows 提供的显示时间戳，支持可变帧率。

对比视图中，**Sem NR**（关闭 NR）与 **NR** 使用同一引擎及输出编码。静态图像以单个未压缩 YUV 帧输入，最大尺寸为 4096 × 2304，透明部分与黑色背景合成。可按 100% 查看、复制或保存为 PNG 或 JPEG。

![对比器控件，两侧均使用同一测试图](docs/screenshots/print-preview.png)

## 下载与使用

1. 前往 [Releases](https://github.com/zezim7/Neural-Video-Reendering/releases/latest) 下载对应显卡的安装程序或便携压缩包：
   - **Windows 安装程序（推荐）：**
     - `VideoNR-NVIDIA-Setup-win-x64.exe` — NVIDIA RTX 显卡
     - `VideoNR-AMD-Setup-win-x64.exe` — AMD Radeon RX 7000 / 9000 显卡
   - **便携版（ZIP）：**
     - `VideoNR-NVIDIA-win64.zip` — NVIDIA RTX 显卡
     - `VideoNR-AMD-win64.zip` — AMD Radeon RX 7000 / 9000 显卡
2. 运行 `.exe` 安装程序并按向导完成安装；若使用便携版，将压缩包完整解压到可写目录后运行 `VideoNR.exe`。

### 开发版的更新功能

点击底部状态栏的 **Verificar atualizações** 查询 GitHub 上的最新稳定版。使用 AMD 或 NVIDIA 安装版时，选择 **Baixar instalador** 下载安装程序。Video NR 验证 SHA-256 校验和后，会显示 **Fechar e instalar**。按提示保存项目并完成安装。便携版用户可点击 **Ver no GitHub** 下载对应显卡的 ZIP 包。

## 系统要求与支持的显卡

- **操作系统：** Windows 11 x64（需安装最新显卡驱动）。

| NR 模式 | 支持的显卡 | 安装包 |
| :--- | :--- | :--- |
| **NVIDIA Original** | RTX 50 系列 | `VideoNR-NVIDIA-win64.zip` |
| **SF310.9.16（性能 / 传统）** | RTX 20–50 系列 | `VideoNR-NVIDIA-win64.zip` |
| **AMD Small / Original** *（实验性）* | Radeon RX 7000 / RX 9000 | `VideoNR-AMD-win64.zip` |

> [!NOTE]
> AMD 模式需要安装 HIP 运行时，目前处于实验阶段。
> 预览和时间戳读取依赖 Windows 已安装的解码器。导出使用引擎自带的解码器。

## 快捷键

### 主编辑器

| 快捷键 | 功能 |
| :--- | :--- |
| `Space` 或点击画面 | 播放 / 暂停 |
| `,` / `.` | 按显示时间戳前后移动一帧 |
| `←` / `→` | 后退 / 前进 1 秒 |
| `Shift` + `←` / `→` | 后退 / 前进 5 秒 |
| `I` / `O` | 在当前位置标记剪辑入点 / 出点 |
| `M` | 静音 / 取消静音预览音频 |
| `Q` | 显示 / 隐藏队列侧栏 |
| `P` | 使用 NR 渲染当前视频帧 |
| `Ctrl` + `Shift` + `P` | 屏幕截图并应用 NR |
| `Ctrl` + `V` | 粘贴剪贴板图片应用 NR |
| `Ctrl` + `O` | 打开视频文件 |
| `Ctrl+Shift+O` | 打开项目 |
| `Ctrl+S` | 保存项目 |
| `Ctrl+Shift+S` | 项目另存为 |
| `C` / `S` | 在播放头切分 |
| `Ctrl+D` / `E` | 复制 / 启用或停用所选片段 |
| `G` / `F` | 闭合未锁定轨道的空隙 / 适应时间线宽度 |
| `Delete` | 删除所选片段；焦点位于素材库时移除库内项目 |
| `Shift+Delete` | 删除片段并闭合该轨的空隙 |
| `Ctrl+Z` / `Ctrl+Y` 或 `Ctrl+Shift+Z` | 撤销 / 重做 |

### 对比预览窗口（`NR`）

| 快捷键 / 操作 | 功能 |
| :--- | :--- |
| `1` / `2` | 切换「适应窗口」与 `100%`（1:1）缩放 |
| 双击画面或 `Ctrl` + 滚轮 | 以光标为中心切换适应 / `100%` |
| 中键拖动，或在 `NR` / `Sem NR` 模式及按住 `Space` 时左键拖动 | `100%` 缩放下平移画面 |
| `←` / `→`（`Shift` + `←` / `→`） | 对比模式下微调分割线 ±2%（±10%） |
| `Ctrl` + `C` | 复制渲染结果到剪贴板 |
| `Ctrl` + `S` | 将渲染结果保存为 PNG |
| `Esc` | 关闭预览窗口 |

## 构建与测试

### 环境要求
- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)
- **MSVC x64**（`cl.exe`，推荐使用 *Developer PowerShell for VS*）或支持 C++20 的 **MinGW-w64 `g++`**
- **Python 3.11+** *（仅在打包完整离线安装包时需要）*
- **[Inno Setup 6](https://jrsoftware.org/isinfo.php)** *（仅在生成 `.exe` 安装程序时需要）*

### 命令

```powershell
# 运行单元测试
dotnet run --project Tests/VideoNR.Tests.csproj
dotnet run --project Tests.Windows/VideoNR.WindowsTests.csproj

# 在兼容 GPU 上验证解压后的便携包，保存测试图、两种渲染结果、裁剪后的 MP4 和参数
dotnet run --project Tests.Windows/VideoNR.WindowsTests.csproj -- --verify-package C:\VideoNR .\results

# 编译编辑器 (build/VideoNR.exe) 与原生适配器 (build/Engine.exe)
./Build.ps1

# 发布独立版并在 dist/ 中打包便携 ZIP 与 Windows 安装程序 (.exe)
./Build.ps1 -SelfContained
python scripts/package-windows.py --vendor NVIDIA --stage-dir dist/stage
./installer/build-installer.ps1 -Vendor NVIDIA
python scripts/package-windows.py --vendor AMD --stage-dir dist/stage
./installer/build-installer.ps1 -Vendor AMD
```

推送 `v*` 标签时，GitHub Actions 会并行构建 NVIDIA 和 AMD 包，检查可执行文件，生成校验和，并在发布前打开两个 ZIP 中的程序。手动运行还会测试安装、修复、显卡厂商冲突和卸载。为拉取请求添加 `test-installers` 标签可测试当前提交，无需上传安装包。移除并重新添加标签可再次测试。

### 项目结构

```text
├── App/                        # .NET 8 WPF 应用
│   ├── Assets/                 # 多分辨率应用图标
│   ├── Helpers/                # DWM 深色模式与 WindowChrome 辅助类
│   ├── Imaging/                # GDI 截图、WIC 图片读写、视频缩略图与帧率探测
│   ├── Models/                 # ClipItem, NrLayer, TimelineSequence, TimelineSegment, TimelineHistory
│   ├── Services/               # EngineLocator, VideoExporter, PrintProcessor, MediaFoundationFrameCodec, MediaFoundationInterop, RawImage, SettingsStore
│   ├── Themes/                 # 共享暗室样式主题 (Theme.xaml)
│   ├── Editor.xaml             # 主界面布局
│   ├── Editor.xaml.cs          # 标题栏、队列、预设与快捷键
│   ├── Editor.Playback.cs      # 播放器、时间标尺、剪辑、拖动与按显示时间戳逐帧步进
│   ├── Editor.Export.cs        # 批量导出与 NR 截图处理流程
│   ├── Editor.Project.cs       # 项目保存与恢复
│   ├── Editor.Preview.cs       # NR 预览、代理与音频波形
│   ├── PrintPreviewWindow.*    # 交互式前后对比与 1:1 平移缩放预览窗口
│   └── ScreenCaptureOverlay.*  # 多显示器区域截图遮罩窗口
├── Engine.cpp                  # 原生 C++20 共享内存适配器（支持 --max-frames）
├── Tests/                      # 单元测试 (.NET 8)
├── docs/screenshots/           # 应用界面截图
├── scripts/                    # Windows 便携 ZIP 打包脚本
└── Build.ps1                   # Windows 构建脚本
```

## 许可证

本项目基于 [GPL-3.0](LICENSE.txt) 开源。便携包中包含的第三方组件与声明详见 [DEPENDENCIAS.md](DEPENDENCIAS.md)。
