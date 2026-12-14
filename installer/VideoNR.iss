#ifndef AppVersion
  #define AppVersion "1.4.0"
#endif
#ifndef GpuVendor
  #define GpuVendor "NVIDIA"
#endif
#ifndef PublishDir
  #define PublishDir "..\dist\stage\NVIDIA"
#endif
#ifndef OutputDir
  #define OutputDir "..\dist"
#endif
#ifndef OutputBaseName
  #define OutputBaseName "VideoNR-NVIDIA-Setup-win-x64"
#endif

[Setup]
AppId={{D4F8A2C1-9B53-4E7A-8C12-6F0E3B9A1D45}
AppName=Video NR
AppVersion={#AppVersion}
AppVerName=Video NR {#AppVersion} ({#GpuVendor})
AppPublisher=Gabriel Toledo
AppPublisherURL=https://github.com/zezim7/Neural-Video-Reendering
AppSupportURL=https://github.com/zezim7/Neural-Video-Reendering/issues
AppUpdatesURL=https://github.com/zezim7/Neural-Video-Reendering/releases
DefaultDirName={autopf}\Video NR
UsePreviousAppDir=yes
DisableProgramGroupPage=yes
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
OutputDir={#OutputDir}
OutputBaseFilename={#OutputBaseName}
SetupIconFile=..\App\Assets\VideoNR.ico
UninstallDisplayIcon={app}\VideoNR.exe
UninstallDisplayName=Video NR ({#GpuVendor})
Compression=lzma2/fast
SolidCompression=no
WizardStyle=modern
CloseApplications=force
CloseApplicationsFilter=VideoNR.exe,Engine.exe,veyra_qml_ui.exe
RestartApplications=no

[Languages]
Name: "brazilianportuguese"; MessagesFile: "compiler:Languages\BrazilianPortuguese.isl"
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Dirs]
Name: "{app}\motor"; Permissions: users-modify

[Files]
Source: "{#PublishDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\Video NR"; Filename: "{app}\VideoNR.exe"
Name: "{autodesktop}\Video NR"; Filename: "{app}\VideoNR.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\VideoNR.exe"; Description: "{cm:LaunchProgram,Video NR}"; Flags: nowait postinstall skipifsilent shellexec
