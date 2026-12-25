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
; Bundled official .NET 8 Desktop Runtime x64 installer (only extracted when the runtime is missing;
; downloaded/cached by scripts\build-release.ps1 under installer\prereq and pinned by SHA-256).
Source: "..\installer\prereq\windowsdesktop-runtime-8.0.34-win-x64.exe"; Flags: dontcopy
Source: "..\dist\installer\app\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "..\LICENSE"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\NOTICE"; DestDir: "{app}"; Flags: ignoreversion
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
const
  RuntimeFileName = 'windowsdesktop-runtime-8.0.34-win-x64.exe';
  RuntimeDownloadPage = 'https://dotnet.microsoft.com/download/dotnet/8.0';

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

function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  ErrorCode: Integer;
  RuntimePath: String;
begin
  Result := '';
  if DesktopRuntime8Installed() then Exit;
  RuntimePath := ExpandConstant('{tmp}\' + RuntimeFileName);
  WizardForm.StatusLabel.Caption := '正在安装 .NET 8 Desktop Runtime（需要管理员授权）...';
  try
    ExtractTemporaryFile(RuntimeFileName);
  except
    Result := '安装 WtHud 需要 .NET 8 Desktop Runtime (x64)，但解压内置运行时安装包失败。' + #13#10 +
              '请手动安装后重试：' + #13#10 + RuntimeDownloadPage;
    Exit;
  end;
  try
    WizardForm.Refresh;
  except
  end;
  // Per-user WtHud install remains non-elevated.  Only when the runtime is missing do we
  // elevate the official runtime installer (UAC); the silent updater never needs this
  // because the runtime is already present after the first install.
  if not ShellExec('runas', RuntimePath, '/install /quiet /norestart', '', SW_HIDE, ewWaitUntilTerminated, ErrorCode) then
  begin
    Result := '安装 WtHud 需要 Microsoft .NET 8 Desktop Runtime (x64)。' + #13#10 +
              '自动安装未启动，可能取消了管理员授权（错误码 ' + IntToStr(ErrorCode) + '）。' + #13#10#13#10 +
              '请重新运行安装程序并在 UAC 提示中选择“是”；或手动安装后重试：' + #13#10 + RuntimeDownloadPage;
    Exit;
  end;
  if not DesktopRuntime8Installed() then
  begin
    Result := '自动安装 .NET 8 Desktop Runtime 未完成或未检测到 8.x 运行时。' + #13#10 +
              '请手动安装后重新运行 WtHud 安装程序：' + #13#10 + RuntimeDownloadPage;
    Exit;
  end;
  WizardForm.StatusLabel.Caption := '正在安装 WtHud...';
end;
