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
AppMutex=VideoNR.Editor.Running
CloseApplications=no
RestartApplications=no

[Languages]
Name: "brazilianportuguese"; MessagesFile: "compiler:Languages\BrazilianPortuguese.isl"
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "{#PublishDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\Video NR"; Filename: "{app}\VideoNR.exe"
Name: "{autodesktop}\Video NR"; Filename: "{app}\VideoNR.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\VideoNR.exe"; Description: "{cm:LaunchProgram,Video NR}"; Flags: nowait postinstall skipifsilent shellexec

[CustomMessages]
brazilianportuguese.DifferentEngine=O motor nesta pasta pertence a outro pacote ou está incompleto. Desinstale o pacote antigo antes de trocar de fabricante.
english.DifferentEngine=This folder contains a different or incomplete engine. Uninstall the previous package before switching GPU vendors.

[Code]
function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  Folder, Manifest, Content: String;
  Raw: AnsiString;
begin
  Result := '';
  Folder := ExpandConstant('{app}\motor\');
  if not DirExists(Folder) then Exit;
  Manifest := Folder + 'package-manifest.json';
  if not FileExists(Manifest) then
    Manifest := Folder + 'versions\2.2.0\package-manifest.json';
  Result := CustomMessage('DifferentEngine');
  if not LoadStringFromFile(Manifest, Raw) then Exit;
  Content := Uppercase(String(Raw));
  StringChangeEx(Content, ' ', '', True);
  StringChangeEx(Content, #9, '', True);
  StringChangeEx(Content, #10, '', True);
  StringChangeEx(Content, #13, '', True);
  if Pos('"GPUPACKAGE":"{#GpuVendor}"', Content) > 0 then Result := '';
end;
