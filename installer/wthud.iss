; WtHud per-user installer (Inno Setup 6)
; Build app files first: scripts\build-release.ps1
; Expects dist\installer\app\ to contain the framework-dependent publish output.

#ifndef MyVersion
  #define MyVersion "1.0.0"
#endif

[Setup]
AppId={{8F1B7C3E-6B2A-4A8E-9C1D-7E5A9B0C2D31}
AppName=WtHud
AppVersion={#MyVersion}
AppPublisher=WtHud
DefaultDirName={localappdata}\Programs\WtHud
DefaultGroupName=WtHud
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir=..\dist
OutputBaseFilename=WtHud-{#MyVersion}-setup
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
UninstallDisplayIcon={app}\WtHud.exe
SetupIconFile=..\src\WarThunderHud\Resources\wthud.ico

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Files]
Source: "..\dist\installer\app\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "..\使用教程.md"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\编队速查卡.md"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\使用说明.txt"; DestDir: "{app}"; Flags: ignoreversion isreadme
Source: "..\公式速查卡.md"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\三套默认配色-hud-theme.json"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\mfd-pages.json"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\mfd-catalog.json"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\presets\*.wthud-preset.json"; DestDir: "{app}\presets"; Flags: ignoreversion
Source: "..\configs\*"; DestDir: "{app}\configs"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\WtHud"; Filename: "{app}\WtHud.exe"
Name: "{group}\WtHud 自定义编辑器"; Filename: "{app}\WtHud.Editor.exe"
Name: "{autodesktop}\WtHud"; Filename: "{app}\WtHud.exe"; Tasks: desktopicon

[Tasks]
Name: "desktopicon"; Description: "创建桌面快捷方式"; GroupDescription: "附加任务:"

[Run]
Filename: "{app}\WtHud.exe"; Description: "启动 WtHud"; Flags: nowait postinstall skipifsilent

[Code]
function DesktopRuntime8Installed(): Boolean;
var
  FindRec: TFindRec;
  Root: String;
begin
  Result := False;
  Root := ExpandConstant('{commonpf}\dotnet\shared\Microsoft.WindowsDesktop.App');
  if not DirExists(Root) then Exit;
  if FindFirst(Root + '\8.*', FindRec) then
  begin
    Result := True;
    FindClose(FindRec);
  end;
end;

procedure InitializeWizard();
begin
  if not DesktopRuntime8Installed() then
    MsgBox('未检测到 .NET 8 Desktop Runtime (x64)。' + #13#10 +
           'WtHud 需要它才能运行，请先安装：' + #13#10 +
           'https://dotnet.microsoft.com/download/dotnet/8.0', mbInformation, MB_OK);
end;
