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
ChangesAssociations=yes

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

[Registry]
Root: HKA; Subkey: "Software\Classes\.vnr"; ValueType: string; ValueName: ""; ValueData: "VideoNR.Project"; Flags: uninsdeletevalue
Root: HKA; Subkey: "Software\Classes\VideoNR.Project"; ValueType: string; ValueName: ""; ValueData: "Projeto Video NR"; Flags: uninsdeletekey
Root: HKA; Subkey: "Software\Classes\VideoNR.Project\DefaultIcon"; ValueType: string; ValueName: ""; ValueData: "{app}\VideoNR.exe,0"
Root: HKA; Subkey: "Software\Classes\VideoNR.Project\shell\open\command"; ValueType: string; ValueName: ""; ValueData: """{app}\VideoNR.exe"" ""%1"""

[Run]
Filename: "{app}\VideoNR.exe"; Description: "{cm:LaunchProgram,Video NR}"; Flags: nowait postinstall skipifsilent shellexec

[CustomMessages]
brazilianportuguese.DifferentEngine=O motor nesta pasta pertence a outro pacote ou está incompleto. Desinstale o pacote antigo antes de trocar de fabricante.
english.DifferentEngine=This folder contains a different or incomplete engine. Uninstall the previous package before switching GPU vendors.

[Code]
function FindManifest(const Folder: String): String;
var
  FindRec: TFindRec;
  Candidate: String;
begin
  Result := Folder + 'package-manifest.json';
  if FileExists(Result) then Exit;
  Result := '';
  if FindFirst(Folder + 'versions\*', FindRec) then
  try
    repeat
      if ((FindRec.Attributes and FILE_ATTRIBUTE_DIRECTORY) <> 0) and
         (FindRec.Name <> '.') and (FindRec.Name <> '..') then
      begin
        Candidate := Folder + 'versions\' + FindRec.Name + '\package-manifest.json';
        if FileExists(Candidate) then
        begin
          Result := Candidate;
          Exit;
        end;
      end;
    until not FindNext(FindRec);
  finally
    FindClose(FindRec);
  end;
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  Folder, Manifest, Content: String;
  Raw: AnsiString;
begin
  Result := '';
  Folder := ExpandConstant('{app}\motor\');
  if not DirExists(Folder) then Exit;
  Manifest := FindManifest(Folder);
  Result := CustomMessage('DifferentEngine');
  if (Manifest = '') or (not LoadStringFromFile(Manifest, Raw)) then Exit;
  Content := Uppercase(String(Raw));
  StringChangeEx(Content, ' ', '', True);
  StringChangeEx(Content, #9, '', True);
  StringChangeEx(Content, #10, '', True);
  StringChangeEx(Content, #13, '', True);
  if Pos('"GPUPACKAGE":"{#GpuVendor}"', Content) > 0 then Result := '';
end;
